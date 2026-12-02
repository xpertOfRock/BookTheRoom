using System.Text;
using Microsoft.EntityFrameworkCore;

using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;

namespace Shared.Messaging.RabbitMq
{
    /// <summary>Receives messages of one queue and passes them to THandler through the inbox.</summary>
    public class RabbitMqConsumer<TContext, THandler>(
        QueueDefinition queue,
        IServiceScopeFactory scopeFactory,
        IOptions<RabbitMqSettings> options,
        ILogger<RabbitMqConsumer<TContext, THandler>> logger) : BackgroundService
        where TContext : DbContext
        where THandler : class, IMessageHandler
    {
        private static readonly TimeSpan ReconnectPause = TimeSpan.FromSeconds(5);

        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
            var failing = false;

            while (!stoppingToken.IsCancellationRequested)
            {
                try
                {
                    await ConsumeUntilDisconnected(() => failing = false, stoppingToken);
                }
                catch (Exception ex) when (!stoppingToken.IsCancellationRequested)
                {
                    if (!failing) logger.LogError(ex, "The consumer of {Queue} is disconnected from RabbitMQ; reconnecting.", queue.Name);
                    failing = true;
                }
                catch (Exception)
                {
                    break; // Normal shutdown.
                }

                try
                {
                    await Task.Delay(ReconnectPause, stoppingToken);
                }
                catch (OperationCanceledException)
                {
                    break;
                }
            }
        }

        private async Task ConsumeUntilDisconnected(Action onConnected, CancellationToken stoppingToken)
        {
            await using var connection = await RabbitMqTopology.CreateFactory(options.Value)
                .CreateConnectionAsync(queue.Name, stoppingToken);

            await using var channel = await connection.CreateChannelAsync(
                new CreateChannelOptions(publisherConfirmationsEnabled: true, publisherConfirmationTrackingEnabled: true), stoppingToken);

            await RabbitMqTopology.DeclareAsync(channel, options.Value, stoppingToken, queue);
            await channel.BasicQosAsync(prefetchSize: 0, prefetchCount: 10, global: false, stoppingToken);

            var disconnected = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            channel.ChannelShutdownAsync += (_, args) =>
            {
                disconnected.TrySetException(new InvalidOperationException($"Channel closed: {args.ReplyText}"));
                return Task.CompletedTask;
            };

            var consumer = new AsyncEventingBasicConsumer(channel);
            consumer.ReceivedAsync += (_, delivery) => HandleDelivery(channel, delivery, stoppingToken);

            await channel.BasicConsumeAsync(queue.Name, autoAck: false, consumer, stoppingToken);

            logger.LogInformation("The consumer of {Queue} is connected to RabbitMQ.", queue.Name);
            onConnected();

            await disconnected.Task.WaitAsync(stoppingToken);
        }

        private async Task HandleDelivery(IChannel channel, BasicDeliverEventArgs delivery, CancellationToken token)
        {
            // The client reuses the body buffer after this method yields: copy it first.
            var body = delivery.Body.ToArray();

            try
            {
                var message = MessageJson.Deserialize<MessageEnvelope>(Encoding.UTF8.GetString(body));

                await using var scope = scopeFactory.CreateAsyncScope();
                var inbox = scope.ServiceProvider.GetRequiredService<InboxProcessor<TContext>>();
                var handler = scope.ServiceProvider.GetRequiredService<THandler>();

                if (!await inbox.ProcessAsync(queue.Name, message, handler, token))
                    logger.LogInformation("Skipped duplicate message {MessageId} ({Type}).", message.MessageId, message.Type);

                await channel.BasicAckAsync(delivery.DeliveryTag, multiple: false, token);
            }
            catch (Exception) when (token.IsCancellationRequested)
            {
                // Shutdown: the message is not acknowledged, so the broker delivers it again.
            }
            catch (Exception ex)
            {
                await RetryOrBury(channel, delivery, body, ex, token);
            }
        }

        private async Task RetryOrBury(IChannel channel, BasicDeliverEventArgs delivery, byte[] body, Exception error, CancellationToken token)
        {
            var attempt = PreviousFailures(delivery.BasicProperties) + 1;

            if (attempt < options.Value.MaxDeliveries)
            {
                logger.LogWarning(error, "Message {MessageId} failed (attempt {Attempt}); it will be retried.", delivery.BasicProperties.MessageId, attempt);
                await channel.BasicRejectAsync(delivery.DeliveryTag, requeue: false, token);
                return;
            }

            logger.LogError(error, "Message {MessageId} failed {Attempt} times; moved to the dead-letter queue.", delivery.BasicProperties.MessageId, attempt);

            // Publish first, acknowledge second: a crash in between duplicates the message but never loses it.
            await channel.BasicPublishAsync(
                string.Empty, queue.DeadName, mandatory: true,
                new BasicProperties
                {
                    Persistent = true,
                    MessageId = delivery.BasicProperties.MessageId,
                    Type = delivery.BasicProperties.Type,
                    ContentType = "application/json",
                    Headers = new Dictionary<string, object?> { ["x-error"] = error.Message }
                },
                body, token);

            await channel.BasicAckAsync(delivery.DeliveryTag, multiple: false, token);
        }

        // RabbitMQ records every dead-lettering in the x-death header: one entry per (queue, reason) with a counter.
        private int PreviousFailures(IReadOnlyBasicProperties properties)
        {
            if (properties.Headers is null || !properties.Headers.TryGetValue("x-death", out var value) || value is not IEnumerable<object> deaths)
                return 0;

            foreach (var death in deaths.OfType<IDictionary<string, object?>>())
            {
                if (Text(death, "queue") == queue.Name && Text(death, "reason") == "rejected")
                    return Convert.ToInt32(death["count"]);
            }

            return 0;

            static string? Text(IDictionary<string, object?> table, string key) =>
                table.TryGetValue(key, out var v) ? v is byte[] bytes ? Encoding.UTF8.GetString(bytes) : v?.ToString() : null;
        }
    }
}
