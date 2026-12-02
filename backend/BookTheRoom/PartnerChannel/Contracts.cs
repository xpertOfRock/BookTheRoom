namespace PartnerChannel
{
    // The channel's own view of the messages: only the fields it reads. BookTheRoom may add others freely.

    public sealed record OrderChanged(
        int OrderId, int HotelId, int RoomNumber, DateTimeOffset CheckIn, DateTimeOffset CheckOut, Guid? ChannelReservationId);

    public sealed record ReservationRejected(Guid ReservationId, string Reason);

    public sealed record InventorySnapshot(List<InventoryRoom> Rooms, List<OrderChanged> Occupancies);

    public sealed record InventoryRoom(int HotelId, string HotelName, string City, int Number, string Name, decimal Price);

    public sealed record ReservationRequested(
        string Partner, Guid ReservationId, int HotelId, int RoomNumber, DateOnly CheckIn, DateOnly CheckOut, string GuestName);

    public sealed record ReservationCancelled(string Partner, Guid ReservationId);

    public sealed record SyncRequested(string Partner, DateTimeOffset RequestedAt);
}
