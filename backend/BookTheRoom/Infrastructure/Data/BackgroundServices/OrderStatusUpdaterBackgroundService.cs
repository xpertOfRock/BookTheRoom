using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Infrastructure.Data.BackgroundServices
{
    // Periodically moves orders between statuses (Awaiting -> Active -> Completed).
    // BackgroundService + PeriodicTimer instead of System.Threading.Timer with an async void
    // callback: the loop is awaited, runs never overlap, exceptions are logged instead of
    // crashing the process, and the loop stops cleanly on shutdown.
    public class OrderStatusUpdaterBackgroundService(
        IServiceScopeFactory scopeFactory,
        ILogger<OrderStatusUpdaterBackgroundService> logger) : BackgroundService
    {
        private static readonly TimeSpan Interval = TimeSpan.FromSeconds(30);

        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
            logger.LogInformation("[START OrderStatusUpdater] background service has been started.");

            using var timer = new PeriodicTimer(Interval);

            try
            {
                do
                {
                    await RunOnce(stoppingToken);
                }
                while (await timer.WaitForNextTickAsync(stoppingToken));
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                // Normal shutdown.
            }

            logger.LogInformation("[STOP OrderStatusUpdater] background service has been stopped.");
        }

        private async Task RunOnce(CancellationToken stoppingToken)
        {
            try
            {
                using var scope = scopeFactory.CreateScope();

                var updater = scope.ServiceProvider.GetRequiredService<IOrderStatusUpdaterService>();

                await updater.UpdateOrderStatus(stoppingToken);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                // One failed run (e.g. DB temporarily unavailable) must not stop future runs.
                logger.LogError(ex, "Failed to update order statuses.");
            }
        }
    }
}
