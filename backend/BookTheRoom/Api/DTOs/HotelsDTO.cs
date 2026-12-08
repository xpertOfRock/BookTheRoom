namespace Api.DTOs
{
    public record HotelsDTO
    (
        int Id,
        string Name,
        string? Preview,
        int Rating,
        string Address,
        // -1 if nobody has rated the hotel yet.
        float? UserScore,
        // Names of HotelService values, for the icons on the card.
        List<string> Services
    );
}
