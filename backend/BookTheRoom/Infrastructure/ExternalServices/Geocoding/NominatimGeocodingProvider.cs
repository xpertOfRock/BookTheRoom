using System.Globalization;
using System.Net;
using System.Text.Json;
using JsonException = System.Text.Json.JsonException;
using Application.Exceptions;
using Application.Settings;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Infrastructure.ExternalServices.Geocoding
{
    /// <summary>
    /// OpenStreetMap geocoding via Nominatim (https://nominatim.org). Free and needs no key, but the public
    /// server allows at most 1 request per second and requires an identifying User-Agent, so calls are serialized.
    /// </summary>
    public class NominatimGeocodingProvider(
        HttpClient http,
        IOptions<GeocodingSettings> options,
        ILogger<NominatimGeocodingProvider> logger) : IGeocodingProvider
    {
        private static readonly SemaphoreSlim Gate = new(1, 1);
        private static DateTime _lastRequestUtc = DateTime.MinValue;
        private static readonly TimeSpan MinInterval = TimeSpan.FromMilliseconds(1100);

        private readonly GeocodingSettings _settings = options.Value;

        public string Name => GeocodingSettings.OpenStreetMap;

        public async Task<GeocodedAddress?> ReverseAsync(double latitude, double longitude, CancellationToken token)
        {
            var url = $"{_settings.NominatimUrl.TrimEnd('/')}/reverse?format=jsonv2&addressdetails=1&zoom=18" +
                      $"&lat={latitude.ToString(CultureInfo.InvariantCulture)}" +
                      $"&lon={longitude.ToString(CultureInfo.InvariantCulture)}" +
                      $"&accept-language={Uri.EscapeDataString(_settings.Language)}";

            using var doc = await GetJsonAsync(url, token);

            // Nominatim answers 200 { "error": "Unable to geocode" } for points with no address (sea, desert...).
            if (doc.RootElement.ValueKind != JsonValueKind.Object || doc.RootElement.TryGetProperty("error", out _))
                return null;

            return Map(doc.RootElement);
        }

        public async Task<IReadOnlyList<GeocodedAddress>> SearchAsync(string query, int limit, CancellationToken token)
        {
            var url = $"{_settings.NominatimUrl.TrimEnd('/')}/search?format=jsonv2&addressdetails=1" +
                      $"&limit={limit}&q={Uri.EscapeDataString(query)}" +
                      $"&accept-language={Uri.EscapeDataString(_settings.Language)}";

            using var doc = await GetJsonAsync(url, token);

            if (doc.RootElement.ValueKind != JsonValueKind.Array) return [];

            return doc.RootElement.EnumerateArray().Select(Map).OfType<GeocodedAddress>().ToList();
        }

        private static GeocodedAddress? Map(JsonElement place)
        {
            if (!TryDouble(place, "lat", out var lat) || !TryDouble(place, "lon", out var lon)) return null;

            var a = place.TryGetProperty("address", out var address) ? address : default;
            string? Get(string name) =>
                a.ValueKind == JsonValueKind.Object && a.TryGetProperty(name, out var v) ? v.GetString() : null;

            var city = AddressFormatting.FirstNonEmpty(
                Get("city"), Get("town"), Get("village"), Get("municipality"), Get("hamlet"), Get("suburb"), Get("county"));

            return new GeocodedAddress(
                Latitude: lat,
                Longitude: lon,
                FormattedAddress: place.TryGetProperty("display_name", out var name) ? name.GetString() ?? "" : "",
                Country: Get("country") ?? string.Empty,
                // Some countries have no states; fall back to the next administrative level, then to the city.
                State: AddressFormatting.FirstNonEmpty(Get("state"), Get("region"), Get("state_district"), Get("county"), city),
                City: city,
                Street: AddressFormatting.Street(
                    AddressFormatting.FirstNonEmpty(Get("road"), Get("pedestrian"), Get("square"), Get("neighbourhood")),
                    Get("house_number"),
                    Get("country_code")),
                PostalCode: Get("postcode") ?? string.Empty);
        }

        private static bool TryDouble(JsonElement e, string name, out double value)
        {
            value = 0;
            return e.TryGetProperty(name, out var v) &&
                   double.TryParse(v.GetString(), NumberStyles.Float, CultureInfo.InvariantCulture, out value);
        }

        private async Task<JsonDocument> GetJsonAsync(string url, CancellationToken token)
        {
            await Gate.WaitAsync(token);
            try
            {
                var wait = _lastRequestUtc + MinInterval - DateTime.UtcNow;
                if (wait > TimeSpan.Zero) await Task.Delay(wait, token);

                using var request = new HttpRequestMessage(HttpMethod.Get, url);
                request.Headers.UserAgent.ParseAdd(_settings.UserAgent);

                using var response = await http.SendAsync(request, token);
                _lastRequestUtc = DateTime.UtcNow;

                if (!response.IsSuccessStatusCode)
                {
                    logger.LogWarning("Nominatim returned {StatusCode} for {Url}", (int)response.StatusCode, url);
                    throw new GeocodingUnavailableException(response.StatusCode == HttpStatusCode.TooManyRequests
                        ? "The map service is busy. Try again in a few seconds."
                        : "The map service is not available right now.");
                }

                return await JsonDocument.ParseAsync(await response.Content.ReadAsStreamAsync(token), cancellationToken: token);
            }
            catch (Exception ex) when (ex is HttpRequestException or JsonException
                                       || (ex is TaskCanceledException && !token.IsCancellationRequested))
            {
                logger.LogWarning(ex, "Nominatim request failed: {Url}", url);
                throw new GeocodingUnavailableException("The map service is not available right now.", ex);
            }
            finally
            {
                Gate.Release();
            }
        }
    }
}
