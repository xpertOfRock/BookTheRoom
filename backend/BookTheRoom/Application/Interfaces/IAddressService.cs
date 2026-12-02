namespace Application.Interfaces
{
    /// <summary>A place found by the geocoder: its coordinates plus the address split into the site's fields.</summary>
    public record GeocodedAddress(
        double Latitude,
        double Longitude,
        string FormattedAddress,
        string Country,
        string State,
        string City,
        string Street,
        string PostalCode)
    {
        public Address ToAddress() => new(Country, State, City, Street, PostalCode);
    }

    /// <summary>Converts coordinates to an address and back (Google Maps or OpenStreetMap, see GeocodingSettings).</summary>
    public interface IAddressService
    {
        /// <summary>Reverse geocoding: the address at the given point, or null if nothing is there (e.g. the ocean).</summary>
        Task<GeocodedAddress?> GetAddressAsync(double latitude, double longitude, CancellationToken token = default);

        /// <summary>Forward geocoding: places that match a free-text query (best match first).</summary>
        Task<IReadOnlyList<GeocodedAddress>> SearchAsync(string query, int limit = 5, CancellationToken token = default);
    }
}
