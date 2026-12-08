using Core.Enums;
using Core.ValueObjects;

namespace Core.Contracts
{
    /// <summary>A hotel in the catalogue: only what the list shows, without comments and rooms.</summary>
    public record HotelSummary(
        int Id,
        string Name,
        string? Preview,
        int Rating,
        Address Address,
        // Null if nobody has rated the hotel yet.
        double? UserScore,
        IReadOnlyList<HotelService> Services);
}
