using Core.Enums;

namespace Api.DTOs
{
    public record UserOrdersDTO
    (
        int OrderId,
        string HotelName,
        int RoomNumber,
        decimal OverallPrice,
        IReadOnlyList<OrderExtraDTO> Extras,
        IReadOnlyList<string> Included,
        DateTimeOffset CheckIn,
        DateTimeOffset CheckOut,
        string Address,
        OrderStatus Status
    );
}
