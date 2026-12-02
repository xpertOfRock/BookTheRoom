using System.Globalization;
using Application.Settings;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace Infrastructure.ExternalServices.Geocoding
{
    /// <summary>
    /// IAddressService on top of the configured map provider (Geocoding:Provider = "OpenStreetMap" | "Google").
    /// Answers are cached, because map providers are rate-limited and addresses practically never change.
    /// </summary>
    public class AddressService(
        IServiceProvider services,
        IOptions<GeocodingSettings> options,
        ICacheService cache) : IAddressService
    {
        public const int MaxQueryLength = 200;

        private IGeocodingProvider Provider =>
            string.Equals(options.Value.Provider, GeocodingSettings.Google, StringComparison.OrdinalIgnoreCase)
                ? services.GetRequiredService<GoogleGeocodingProvider>()
                : services.GetRequiredService<NominatimGeocodingProvider>();

        public async Task<GeocodedAddress?> GetAddressAsync(double latitude, double longitude, CancellationToken token = default)
        {
            if (!IsValid(latitude, longitude))
                throw new ArgumentOutOfRangeException(nameof(latitude), "Latitude must be in [-90, 90] and longitude in [-180, 180].");

            var provider = Provider;
            // ~1 m precision: nearby clicks on the map share one cache entry.
            var key = string.Create(CultureInfo.InvariantCulture,
                $"geo:{provider.Name}:{options.Value.Language}:rev:{latitude:F5},{longitude:F5}");

            var cached = await cache.GetAsync<CachedResult>(key, token);
            if (cached is not null) return cached.Items.FirstOrDefault();

            var found = await provider.ReverseAsync(latitude, longitude, token);
            await cache.SetAsync(key, new CachedResult(found is null ? [] : [found]), token);
            return found;
        }

        public async Task<IReadOnlyList<GeocodedAddress>> SearchAsync(string query, int limit = 5, CancellationToken token = default)
        {
            query = (query ?? string.Empty).Trim();
            if (query.Length < 3) return [];
            if (query.Length > MaxQueryLength) query = query[..MaxQueryLength];
            limit = Math.Clamp(limit, 1, 10);

            var provider = Provider;
            var key = $"geo:{provider.Name}:{options.Value.Language}:search:{limit}:{query.ToLowerInvariant()}";

            var cached = await cache.GetAsync<CachedResult>(key, token);
            if (cached is not null) return cached.Items;

            var found = await provider.SearchAsync(query, limit, token);
            await cache.SetAsync(key, new CachedResult(found.ToList()), token);
            return found;
        }

        public static bool IsValid(double latitude, double longitude) =>
            latitude is >= -90 and <= 90 && longitude is >= -180 and <= 180 &&
            double.IsFinite(latitude) && double.IsFinite(longitude);

        // A wrapper object so that "nothing found" can be cached too (the cache stores classes only).
        public record CachedResult(List<GeocodedAddress> Items);
    }
}
