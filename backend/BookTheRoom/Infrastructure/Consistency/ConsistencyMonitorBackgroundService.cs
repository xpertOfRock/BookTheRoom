using Application.Consistency;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Infrastructure.Consistency
{
    /// <summary>Starts an audit of the partners every minute and of the payments every ten minutes.</summary>
    public class ConsistencyMonitorBackgroundService(
        IServiceScopeFactory scopeFactory,
        ILogger<ConsistencyMonitorBackgroundService> logger) : BackgroundService
    {
        public static readonly TimeSpan Interval = TimeSpan.FromMinutes(1);
        private const int PaymentsEvery = 10;

        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
            using var timer = new PeriodicTimer(Interval);
            var round = 0;

            try
            {
                do
                {
                    await Run(a => a.RequestAuditAsync(stoppingToken));
                    if (round++ % PaymentsEvery == 0) await Run(a => a.AuditPaymentsAsync(stoppingToken));
                }
                while (await timer.WaitForNextTickAsync(stoppingToken));
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                // Normal shutdown.
            }
        }

        private async Task Run(Func<IConsistencyAuditor, Task> audit)
        {
            try
            {
                await using var scope = scopeFactory.CreateAsyncScope();
                await audit(scope.ServiceProvider.GetRequiredService<IConsistencyAuditor>());
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                logger.LogError(ex, "The consistency audit failed; it will be repeated.");
            }
        }
    }
}
