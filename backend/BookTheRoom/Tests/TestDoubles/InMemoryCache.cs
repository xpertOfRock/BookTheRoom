using Application.Interfaces;

namespace Tests.TestDoubles
{
    /// <summary>ICacheService in a dictionary. Remembers the lifetimes, so tests can check them.</summary>
    internal sealed class InMemoryCache : ICacheService
    {
        private readonly Dictionary<string, object> _items = new();

        public Dictionary<string, TimeSpan?> Lifetimes { get; } = new();

        public Task<T?> GetAsync<T>(string key, CancellationToken token = default) where T : class =>
            Task.FromResult(_items.TryGetValue(key, out var v) ? (T?)v : null);

        public Task SetAsync<T>(string key, T value, CancellationToken token = default) where T : class
        {
            _items[key] = value;
            Lifetimes[key] = null;
            return Task.CompletedTask;
        }

        public Task SetAsync<T>(string key, T value, TimeSpan lifetime, CancellationToken token = default) where T : class
        {
            _items[key] = value;
            Lifetimes[key] = lifetime;
            return Task.CompletedTask;
        }

        public Task RemoveAsync(string key, CancellationToken token = default)
        {
            _items.Remove(key);
            Lifetimes.Remove(key);
            return Task.CompletedTask;
        }
    }
}
