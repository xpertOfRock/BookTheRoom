using Application.Ai;
using Microsoft.Extensions.DependencyInjection;

namespace Infrastructure.Ai
{
    /// <summary>Uses its own database context: saving the usage must not save unfinished changes of the caller.</summary>
    public class AiUsageStore(IServiceScopeFactory scopeFactory, TimeProvider time) : IAiUsageStore
    {
        public async Task<decimal> GetCostTodayAsync(string? purpose = null, CancellationToken token = default)
        {
            await using var scope = scopeFactory.CreateAsyncScope();
            var context = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            var today = new DateTimeOffset(time.GetUtcNow().UtcDateTime.Date, TimeSpan.Zero);

            return await context.AiUsages
                .Where(u => u.CreatedAt >= today && (purpose == null || u.Purpose == purpose))
                .SumAsync(u => u.CostUsd, token);
        }

        public async Task AddAsync(AiUsage usage, CancellationToken token = default)
        {
            await using var scope = scopeFactory.CreateAsyncScope();
            var context = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            context.AiUsages.Add(usage);
            await context.SaveChangesAsync(token);
        }
    }
}
