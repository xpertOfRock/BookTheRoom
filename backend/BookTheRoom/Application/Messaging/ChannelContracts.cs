namespace Application.Messaging
{
    // Messages received from the partners (external sales channels). Dates are whole days: [CheckIn, CheckOut).
    public sealed record ChannelReservationRequested(
        string Partner, Guid ReservationId, int HotelId, int RoomNumber, DateOnly CheckIn, DateOnly CheckOut, string GuestName);

    public sealed record ChannelReservationCancelled(string Partner, Guid ReservationId);

    // Messages sent to the partners. An accepted reservation is announced
    // by the ordinary "order.confirmed" event that carries its ChannelReservationId.
    public sealed record ChannelReservationRejected(Guid ReservationId, string Reason);

    public sealed record InventoryRoom(int HotelId, string HotelName, string City, int Number, string Name, decimal Price);

    public sealed record InventoryOccupancy(
        int OrderId, int HotelId, int RoomNumber, DateTimeOffset CheckIn, DateTimeOffset CheckOut, Guid? ChannelReservationId);

    /// <summary>Everything a channel needs to start selling: the rooms and the bookings that occupy them.</summary>
    public sealed record InventorySnapshot(List<InventoryRoom> Rooms, List<InventoryOccupancy> Occupancies);

    public interface IInventoryReader
    {
        Task<InventorySnapshot> ReadAsync(CancellationToken token = default);
    }
}
