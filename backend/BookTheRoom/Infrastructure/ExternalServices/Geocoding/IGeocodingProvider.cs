namespace Infrastructure.ExternalServices.Geocoding
{
    /// <summary>
    /// One map provider (Google, OpenStreetMap). Implementations return null / empty when nothing is found
    /// and throw GeocodingUnavailableException when the provider itself fails.
    /// </summary>
    public interface IGeocodingProvider
    {
        string Name { get; }

        Task<GeocodedAddress?> ReverseAsync(double latitude, double longitude, CancellationToken token);

        Task<IReadOnlyList<GeocodedAddress>> SearchAsync(string query, int limit, CancellationToken token);
    }

    internal static class AddressFormatting
    {
        // Countries that write the house number before the street name ("8440 Sunset Boulevard").
        private static readonly HashSet<string> NumberFirst = new(StringComparer.OrdinalIgnoreCase)
        {
            "us", "ca", "gb", "ie", "au", "nz", "fr", "il", "ph", "sg", "za", "in"
        };

        public static string Street(string? road, string? houseNumber, string? countryCode)
        {
            if (string.IsNullOrWhiteSpace(road)) return houseNumber?.Trim() ?? string.Empty;
            if (string.IsNullOrWhiteSpace(houseNumber)) return road.Trim();

            return countryCode is not null && NumberFirst.Contains(countryCode)
                ? $"{houseNumber.Trim()} {road.Trim()}"
                : $"{road.Trim()} {houseNumber.Trim()}";
        }

        public static string FirstNonEmpty(params string?[] values) =>
            values.FirstOrDefault(v => !string.IsNullOrWhiteSpace(v))?.Trim() ?? string.Empty;
    }
}
