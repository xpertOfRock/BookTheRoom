using Microsoft.Extensions.Logging;

namespace Infrastructure.Caching
{
    // ICacheService on top of IDistributedCache (Redis). Every entry gets a TTL, so a missed
    // invalidation can only serve stale data for a limited time. Cache errors are logged and
    // swallowed: the database remains the source of truth and requests keep working without Redis.
    public class DistributedCacheService(
        IDistributedCache distributedCache,
        ILogger<DistributedCacheService> logger) : ICacheService
    {
        private static readonly DistributedCacheEntryOptions EntryOptions = new()
        {
            AbsoluteExpirationRelativeToNow = TimeSpan.FromMinutes(30)
        };

        private static readonly JsonSerializerSettings SerializerSettings = new()
        {
            ReferenceLoopHandling = ReferenceLoopHandling.Ignore
        };

        public async Task<T?> GetAsync<T>(string key, CancellationToken token = default) where T : class
        {
            try
            {
                var cached = await distributedCache.GetStringAsync(key, token);

                return string.IsNullOrEmpty(cached)
                    ? null
                    : JsonConvert.DeserializeObject<T>(cached, SerializerSettings);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                logger.LogWarning(ex, "Cache read failed for key {CacheKey}", key);
                return null;
            }
        }

        public Task SetAsync<T>(string key, T value, CancellationToken token = default) where T : class =>
            SetAsync(key, value, EntryOptions, token);

        public Task SetAsync<T>(string key, T value, TimeSpan lifetime, CancellationToken token = default) where T : class =>
            SetAsync(key, value, new DistributedCacheEntryOptions { AbsoluteExpirationRelativeToNow = lifetime }, token);

        private async Task SetAsync<T>(string key, T value, DistributedCacheEntryOptions entryOptions, CancellationToken token) where T : class
        {
            try
            {
                var json = JsonConvert.SerializeObject(value, SerializerSettings);

                await distributedCache.SetStringAsync(key, json, entryOptions, token);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                logger.LogWarning(ex, "Cache write failed for key {CacheKey}", key);
            }
        }

        public async Task RemoveAsync(string key, CancellationToken token = default)
        {
            try
            {
                await distributedCache.RemoveAsync(key, token);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                logger.LogWarning(ex, "Cache invalidation failed for key {CacheKey}", key);
            }
        }
    }
}
