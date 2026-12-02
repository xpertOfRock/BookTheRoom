using Application.Exceptions;
using Application.UseCases.Validators.Address;

namespace Application.UseCases.Handlers.CommandHandlers.Hotel
{
    /// <summary>
    /// Binds a hotel's address to its coordinates: when the coordinates are given and some address fields are
    /// empty, the missing fields are taken from the map (reverse geocoding). Fields typed by the admin always win.
    /// </summary>
    internal static class HotelAddressResolver
    {
        public sealed record Resolution(Address? Address, string? Error)
        {
            public bool IsValid => Error is null;
        }

        public static async Task<Resolution> ResolveAsync(
            IAddressService addressService,
            Address? typed,
            double? latitude,
            double? longitude,
            CancellationToken token)
        {
            var address = typed ?? new Address("", "", "", "", "");

            if (latitude is double lat && longitude is double lng && !IsComplete(address))
            {
                try
                {
                    var found = await addressService.GetAddressAsync(lat, lng, token);
                    if (found is not null) address = Merge(address, found);
                }
                catch (GeocodingUnavailableException)
                {
                    // The map is down: keep what the admin typed, the validation below explains what is missing.
                }
            }

            var validation = new AddressValidator().Validate(address);

            return validation.IsValid
                ? new Resolution(address, null)
                : new Resolution(null, (latitude is not null && longitude is not null
                    ? "Couldn't fill the whole address from the map point. Please complete it manually: "
                    : "") + string.Join(" ", validation.Errors.Select(e => e.ErrorMessage)));
        }

        private static bool IsComplete(Address a) =>
            !string.IsNullOrWhiteSpace(a.Country) && !string.IsNullOrWhiteSpace(a.State) &&
            !string.IsNullOrWhiteSpace(a.City) && !string.IsNullOrWhiteSpace(a.Street) &&
            !string.IsNullOrWhiteSpace(a.PostalCode);

        private static Address Merge(Address typed, GeocodedAddress found) => new(
            Pick(typed.Country, found.Country, 100),
            Pick(typed.State, found.State, 100),
            Pick(typed.City, found.City, 100),
            Pick(typed.Street, found.Street, 200),
            Pick(typed.PostalCode, found.PostalCode, 20));

        private static string Pick(string? typed, string? found, int maxLength)
        {
            if (!string.IsNullOrWhiteSpace(typed)) return typed.Trim();
            var value = (found ?? string.Empty).Trim();
            return value.Length > maxLength ? value[..maxLength] : value;
        }
    }
}
