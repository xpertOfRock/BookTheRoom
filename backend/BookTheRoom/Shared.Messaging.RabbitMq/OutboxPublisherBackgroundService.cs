
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Shared.Messaging.RabbitMq
{
    /// <summary>
    /// Drains the outbox. While the broker is down, bookings keep working:
    /// events accumulate in the database and are published when it comes back.
    /// </summary>
    public class OutboxPublisherBackgroundService<TContext>(
        IServiceScopeFactory scopeFactory,
        IOptions<RabbitMqSettings> options,
        ILogger<OutboxPublisherBackgroundService<TContext>> logger) : BackgroundService where TContext : DbContext
    {
        private static readonly TimeSpan FailurePause = TimeSpan.FromSeconds(5);

        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
            var poll = TimeSpan.FromMilliseconds(options.Value.OutboxPollMilliseconds);
            var failing = false;
            var nextCleanup = DateTime.UtcNow;

            while (!stoppingToken.IsCancellationRequested)
            {
                var pause = poll;

                try
                {
                    await using var scope = scopeFactory.CreateAsyncScope();

                    var outbox = scope.ServiceProvider.GetRequiredService<OutboxProcessor<TContext>>();

                    if (DateTime.UtcNow >= nextCleanup)
                    {
                        await outbox.DeleteOldAsync(stoppingToken);
                        nextCleanup = DateTime.UtcNow.AddHours(1);
                    }

                    var published = await outbox.PublishBatchAsync(stoppingToken);

                    // A full batch means there is probably more: continue without waiting.
                    if (published == OutboxProcessor<TContext>.BatchSize) pause = TimeSpan.Zero;

                    if (failing && published > 0)
                    {
                        logger.LogInformation("Outbox publishing has recovered.");
                        failing = false;
                    }
                }
                catch (Exception ex) when (!stoppingToken.IsCancellationRequested)
                {
                    // Log the outage once, not every few seconds while it lasts.
                    if (!failing) logger.LogError(ex, "Could not publish outbox events; they stay in the database and will be retried.");
                    failing = true;
                    pause = FailurePause;
                }
                catch (Exception)
                {
                    break; // Normal shutdown.
                }

                try
                {
                    await Task.Delay(pause, stoppingToken);
                }
                catch (OperationCanceledException)
                {
                    break;
                }
            }
        }
    }
}
