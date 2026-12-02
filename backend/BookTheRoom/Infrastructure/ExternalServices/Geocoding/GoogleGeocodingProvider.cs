using System.Globalization;
using System.Text.Json;
using JsonException = System.Text.Json.JsonException;
using Application.Exceptions;
using Application.Settings;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Infrastructure.ExternalServices.Geocoding
{
    /// <summary>
    /// Google Maps Geocoding API (https://developers.google.com/maps/documentation/geocoding).
    /// Needs Geocoding:GoogleApiKey with the "Geocoding API" enabled in Google Cloud.
    /// </summary>
    public class GoogleGeocodingProvider(
        HttpClient http,
        IOptions<GeocodingSettings> options,
        ILogger<GoogleGeocodingProvider> logger) : IGeocodingProvider
    {
        private const string BaseUrl = "https://maps.googleapis.com/maps/api/geocode/json";
        private readonly GeocodingSettings _settings = options.Value;

        public string Name => GeocodingSettings.Google;

        public async Task<GeocodedAddress?> ReverseAsync(double latitude, double longitude, CancellationToken token)
        {
            var latlng = $"{latitude.ToString(CultureInfo.InvariantCulture)},{longitude.ToString(CultureInfo.InvariantCulture)}";
            var results = await QueryAsync($"latlng={latlng}", token);
            return results.FirstOrDefault();
        }

        public async Task<IReadOnlyList<GeocodedAddress>> SearchAsync(string query, int limit, CancellationToken token)
        {
            var results = await QueryAsync($"address={Uri.EscapeDataString(query)}", token);
            return results.Take(limit).ToList();
        }

        private async Task<List<GeocodedAddress>> QueryAsync(string parameters, CancellationToken token)
        {
            if (string.IsNullOrWhiteSpace(_settings.GoogleApiKey))
                throw new GeocodingUnavailableException("Google Maps is selected, but Geocoding:GoogleApiKey is not set.");

            var url = $"{BaseUrl}?{parameters}&language={Uri.EscapeDataString(_settings.Language)}" +
                      $"&key={Uri.EscapeDataString(_settings.GoogleApiKey)}";

            JsonDocument doc;
            try
            {
                using var response = await http.GetAsync(url, token);
                response.EnsureSuccessStatusCode();
                doc = await JsonDocument.ParseAsync(await response.Content.ReadAsStreamAsync(token), cancellationToken: token);
            }
            catch (Exception ex) when (ex is HttpRequestException or JsonException
                                       || (ex is TaskCanceledException && !token.IsCancellationRequested))
            {
                logger.LogWarning(ex, "Google geocoding request failed ({Parameters})", parameters);
                throw new GeocodingUnavailableException("The map service is not available right now.", ex);
            }

            using (doc)
            {
                var status = doc.RootElement.GetProperty("status").GetString();

                switch (status)
                {
                    case "OK":
                        return doc.RootElement.GetProperty("results").EnumerateArray().Select(Map).ToList();
                    case "ZERO_RESULTS":
                        return [];
                    default:
                        // REQUEST_DENIED (bad key / API not enabled), OVER_QUERY_LIMIT, INVALID_REQUEST, UNKNOWN_ERROR.
                        var message = doc.RootElement.TryGetProperty("error_message", out var m) ? m.GetString() : null;
                        logger.LogWarning("Google geocoding returned {Status}: {Message}", status, message);
                        throw new GeocodingUnavailableException(status == "OVER_QUERY_LIMIT"
                            ? "The map service quota is exceeded. Try again later."
                            : "The map service is not available right now.");
                }
            }
        }

        private static GeocodedAddress Map(JsonElement result)
        {
            var components = result.GetProperty("address_components").EnumerateArray().ToList();

            (string Long, string Short)? Find(string type)
            {
                foreach (var c in components)
                {
                    if (c.GetProperty("types").EnumerateArray().Any(t => t.GetString() == type))
                        return (c.GetProperty("long_name").GetString() ?? "", c.GetProperty("short_name").GetString() ?? "");
                }
                return null;
            }

            var country = Find("country");
            var city = AddressFormatting.FirstNonEmpty(
                Find("locality")?.Long, Find("postal_town")?.Long,
                Find("administrative_area_level_3")?.Long, Find("administrative_area_level_2")?.Long);
            var location = result.GetProperty("geometry").GetProperty("location");

            return new GeocodedAddress(
                Latitude: location.GetProperty("lat").GetDouble(),
                Longitude: location.GetProperty("lng").GetDouble(),
                FormattedAddress: result.GetProperty("formatted_address").GetString() ?? "",
                Country: country?.Long ?? string.Empty,
                State: AddressFormatting.FirstNonEmpty(
                    Find("administrative_area_level_1")?.Long, Find("administrative_area_level_2")?.Long, city),
                City: city,
                Street: AddressFormatting.Street(Find("route")?.Long, Find("street_number")?.Long, country?.Short),
                PostalCode: Find("postal_code")?.Long ?? string.Empty);
        }
    }
}
