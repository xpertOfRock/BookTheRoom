namespace Application.DTOs
{
    public record UserOrdersDTO
    (
        int OrderId,
        string HotelName,
        int RoomNumber,
        decimal OverallPrice,
        IReadOnlyList<OrderExtra> Extras,
        // Facilities of the hotel that are included in the room price (as the hotel lists them now).
        IReadOnlyList<HotelService> Included,
        DateTimeOffset CheckIn,
        DateTimeOffset CheckOut,
        string Address,
        OrderStatus Status
    );
}
