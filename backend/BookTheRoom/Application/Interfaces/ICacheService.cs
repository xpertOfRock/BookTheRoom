namespace Application.Interfaces
{
    // Best-effort cache used by handlers (cache-aside). Implementations must not throw when
    // the cache backend is unavailable: a cache miss is returned / the write is skipped instead.
    public interface ICacheService
    {
        Task<T?> GetAsync<T>(string key, CancellationToken token = default) where T : class;
        Task SetAsync<T>(string key, T value, CancellationToken token = default) where T : class;
        Task RemoveAsync(string key, CancellationToken token = default);
    }
}
