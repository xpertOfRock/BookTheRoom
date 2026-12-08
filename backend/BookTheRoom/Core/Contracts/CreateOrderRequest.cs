using Core.Enums;

namespace Core.Contracts
{
    public record CreateOrderRequest
    (
        string NonceFromClient,
        string Email,
        string Number,
        string FirstName,
        string LastName,
        DateTimeOffset CheckIn,
        DateTimeOffset CheckOut,
        // Paid facilities of the hotel to add, e.g. ["Breakfast", "Parking"]. The price comes from the hotel, not from the client.
        IReadOnlyList<HotelService>? Extras = null
    );
}
