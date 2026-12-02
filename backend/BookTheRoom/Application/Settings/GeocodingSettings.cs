namespace Application.Settings
{
    /// <summary>
    /// "Geocoding" configuration section.
    /// Provider = "OpenStreetMap" (default, free, no key) or "Google" (requires GoogleApiKey).
    /// </summary>
    public class GeocodingSettings
    {
        public const string OpenStreetMap = "OpenStreetMap";
        public const string Google = "Google";

        public string Provider { get; set; } = OpenStreetMap;

        /// <summary>Server key with the Geocoding API enabled. Only used when Provider = "Google".</summary>
        public string? GoogleApiKey { get; set; }

        public string NominatimUrl { get; set; } = "https://nominatim.openstreetmap.org";

        /// <summary>Nominatim's usage policy requires an identifying User-Agent.</summary>
        public string UserAgent { get; set; } = "BookTheRoom/1.0 (student project)";

        /// <summary>Language of the returned address parts (country names must match the site's country list).</summary>
        public string Language { get; set; } = "en";
    }
}
