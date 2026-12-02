using System.Text;
using Microsoft.Extensions.Options;
using RabbitMQ.Client;

namespace Shared.Messaging.RabbitMq
{
    public sealed record QueueState(string Name, uint Messages, uint Consumers, uint Retrying, uint Dead, List<DeadMessage> DeadMessages);

    public sealed record DeadMessage(string? MessageId, string? Type, string? Error);

    /// <summary>State of the queues and manual handling of the messages that could not be processed.</summary>
    public class QueueInspector(IOptions<RabbitMqSettings> options)
    {
        private const int PreviewSize = 10;

        private IEnumerable<QueueDefinition> Queues => options.Value.Partners.Select(RabbitMqTopology.Partner)
            .Prepend(RabbitMqTopology.ChannelRequests).Prepend(RabbitMqTopology.Notifications);

        public async Task<List<QueueState>> GetStateAsync(CancellationToken token = default)
        {
            await using var connection = await Connect(token);
            await using var channel = await connection.CreateChannelAsync(cancellationToken: token);
            await RabbitMqTopology.DeclareAsync(channel, options.Value, token);

            var states = new List<QueueState>();

            foreach (var queue in Queues)
            {
                var main = await channel.QueueDeclarePassiveAsync(queue.Name, token);

                states.Add(new QueueState(queue.Name, main.MessageCount, main.ConsumerCount,
                    await channel.MessageCountAsync(queue.RetryName, token),
                    await channel.MessageCountAsync(queue.DeadName, token),
                    await PeekDead(channel, queue, token)));
            }

            return states;
        }

        /// <summary>Returns the dead messages to their consumer. Null if there is no such queue.</summary>
        public async Task<int?> RetryDeadAsync(string queueName, CancellationToken token = default)
        {
            if (Queues.FirstOrDefault(q => q.Name == queueName) is not QueueDefinition queue) return null;

            await using var connection = await Connect(token);
            await using var channel = await connection.CreateChannelAsync(
                new CreateChannelOptions(publisherConfirmationsEnabled: true, publisherConfirmationTrackingEnabled: true), token);

            // Only those that are there now: a message may come back while this loop is running.
            var count = (int)await channel.MessageCountAsync(queue.DeadName, token);
            var moved = 0;

            for (; moved < count; moved++)
            {
                if (await channel.BasicGetAsync(queue.DeadName, autoAck: false, token) is not BasicGetResult message) break;

                // New properties without the x-death header, so that all attempts are available again.
                await channel.BasicPublishAsync(string.Empty, queue.Name, mandatory: true, new BasicProperties
                {
                    Persistent = true,
                    MessageId = message.BasicProperties.MessageId,
                    Type = message.BasicProperties.Type,
                    ContentType = "application/json"
                }, message.Body, token);

                await channel.BasicAckAsync(message.DeliveryTag, multiple: false, token);
            }

            return moved;
        }

        /// <summary>Deletes the dead messages for good. Null if there is no such queue.</summary>
        public async Task<int?> DeleteDeadAsync(string queueName, CancellationToken token = default)
        {
            if (Queues.FirstOrDefault(q => q.Name == queueName) is not QueueDefinition queue) return null;

            await using var connection = await Connect(token);
            await using var channel = await connection.CreateChannelAsync(cancellationToken: token);
            return (int)await channel.QueuePurgeAsync(queue.DeadName, token);
        }

        private async Task<IConnection> Connect(CancellationToken token)
        {
            var factory = RabbitMqTopology.CreateFactory(options.Value);
            // An administrator is waiting for the page.
            factory.RequestedConnectionTimeout = TimeSpan.FromSeconds(3);
            return await factory.CreateConnectionAsync("queue-inspector", token);
        }

        private static async Task<List<DeadMessage>> PeekDead(IChannel channel, QueueDefinition queue, CancellationToken token)
        {
            var messages = new List<DeadMessage>();
            var lastTag = 0ul;

            while (messages.Count < PreviewSize && await channel.BasicGetAsync(queue.DeadName, autoAck: false, token) is BasicGetResult message)
            {
                lastTag = message.DeliveryTag;
                var error = message.BasicProperties.Headers?.TryGetValue("x-error", out var value) == true && value is byte[] bytes
                    ? Encoding.UTF8.GetString(bytes) : null;
                messages.Add(new DeadMessage(message.BasicProperties.MessageId, message.BasicProperties.Type, error));
            }

            // Put them back: looking must not change anything.
            if (lastTag > 0) await channel.BasicNackAsync(lastTag, multiple: true, requeue: true, token);

            return messages;
        }
    }
}
