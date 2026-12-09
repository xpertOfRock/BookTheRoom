namespace Application.Interfaces
{
    // Best-effort cache used by handlers (cache-aside). Implementations must not throw when
    // the cache backend is unavailable: a cache miss is returned / the write is skipped instead.
    public interface ICacheService
    {
        Task<T?> GetAsync<T>(string key, CancellationToken token = default) where T : class;
        Task SetAsync<T>(string key, T value, CancellationToken token = default) where T : class;
        /// <summary>For values that never become stale (e.g. keyed by a hash of their source): a longer lifetime.</summary>
        Task SetAsync<T>(string key, T value, TimeSpan lifetime, CancellationToken token = default) where T : class;
        Task RemoveAsync(string key, CancellationToken token = default);
    }
}
