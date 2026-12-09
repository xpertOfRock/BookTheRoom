using Core.Enums;
using Core.Entities;
using Core.ValueObjects;

namespace Core.Contracts
{
    public record UpdateApartmentRequest
    (
        string Title,
        string Description,
        decimal Price,
        Address Address,
        List<string>? Images,
        string? Telegram,
        string? Instagram,
        // The form always sends the full list, so the saved one is replaced; null clears it.
        List<HotelService>? Amenities = null
    );
}
