using Core.Enums;
using Core.ValueObjects;

namespace Core.Contracts
{
    /// <summary>An apartment in a list: only what the list shows, without comments and chats.</summary>
    public record ApartmentSummary(
        int Id,
        string Title,
        decimal PriceForNight,
        Address Address,
        DateTime CreatedAt,
        string? Preview,
        // Null if nobody has rated the apartment yet.
        double? UserScore,
        IReadOnlyList<HotelService>? Amenities = null);
}
