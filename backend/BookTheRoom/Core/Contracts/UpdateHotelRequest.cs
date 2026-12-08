using Core.ValueObjects;

namespace Core.Contracts
{
    public record UpdateHotelRequest
    (
        string Name,
        string Description,
        int Rating,
        List<HotelServiceItem> Services,
        Address Address,
        List<string>? Images,
        double? Latitude = null,
        double? Longitude = null
    );
}
