namespace Application.Settings
{
    /// <summary>"Geocoding" configuration section (OpenStreetMap / Nominatim, free, no key). The defaults are enough.</summary>
    public class GeocodingSettings
    {
        public string NominatimUrl { get; set; } = "https://nominatim.openstreetmap.org";

        /// <summary>Nominatim's usage policy requires an identifying User-Agent.</summary>
        public string UserAgent { get; set; } = "BookTheRoom/1.0 (student project)";

        /// <summary>Language of the returned address parts (country names must match the site's country list).</summary>
        public string Language { get; set; } = "en";
    }
}
