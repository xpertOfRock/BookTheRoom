using System.Text;

using Microsoft.Extensions.Options;
using RabbitMQ.Client;

namespace Shared.Messaging.RabbitMq
{
    /// <summary>Publishes with confirms over one long-lived connection, reopened after a failure.</summary>
    public sealed class RabbitMqPublisher(IOptions<RabbitMqSettings> options) : IMessagePublisher, IAsyncDisposable
    {
        private readonly SemaphoreSlim _gate = new(1, 1);
        private IConnection? _connection;
        private IChannel? _channel;

        public async Task PublishAsync(MessageEnvelope message, CancellationToken token = default)
        {
            await _gate.WaitAsync(token);
            try
            {
                var channel = await GetChannelAsync(token);

                var properties = new BasicProperties
                {
                    Persistent = true,
                    MessageId = message.MessageId.ToString(),
                    Type = message.Type,
                    ContentType = "application/json"
                };

                // With confirmation tracking the call throws if the broker refuses the message.
                await channel.BasicPublishAsync(
                    RabbitMqTopology.EventsExchange, message.Type, mandatory: false, properties,
                    Encoding.UTF8.GetBytes(MessageJson.Serialize(message)), token);
            }
            catch
            {
                await CloseAsync();
                throw;
            }
            finally
            {
                _gate.Release();
            }
        }

        private async Task<IChannel> GetChannelAsync(CancellationToken token)
        {
            if (_channel is { IsOpen: true }) return _channel;

            await CloseAsync();

            _connection = await RabbitMqTopology.CreateFactory(options.Value).CreateConnectionAsync(AppDomain.CurrentDomain.FriendlyName + "-outbox", token);

            _channel = await _connection.CreateChannelAsync(
                new CreateChannelOptions(publisherConfirmationsEnabled: true, publisherConfirmationTrackingEnabled: true), token);

            await RabbitMqTopology.DeclareAsync(_channel, options.Value, token);

            return _channel;
        }

        private async Task CloseAsync()
        {
            var (channel, connection) = (_channel, _connection);
            (_channel, _connection) = (null, null);

            try
            {
                if (channel is not null) await channel.DisposeAsync();
                if (connection is not null) await connection.DisposeAsync();
            }
            catch (Exception)
            {
                // The connection is already broken; a new one is opened for the next message.
            }
        }

        public async ValueTask DisposeAsync()
        {
            await CloseAsync();
            _gate.Dispose();
        }
    }
}
