namespace Application.Messaging
{
    /// <summary>
    /// Fact about an order, published to other services. Deliberately carries no personal data
    /// (name, e-mail, phone): consumers inside this application load it from the database.
    /// </summary>
    public sealed record OrderEvent
    (
        int OrderId,
        int HotelId,
        int RoomNumber,
        DateTimeOffset CheckIn,
        DateTimeOffset CheckOut,
        OrderStatus Status,
        OrderChangeReason Reason,
        // Set when the room was sold by the partner channel.
        Guid? ChannelReservationId = null
    )
    {
        public static OrderEvent From(Order order, OrderStatus status, OrderChangeReason reason) =>
            new(order.Id, order.HotelId, order.RoomNumber, order.CheckIn, order.CheckOut, status, reason, order.ChannelReservationId);
    }

    // Serialized by name: renaming a value breaks events that are already stored or queued.
    public enum OrderChangeReason
    {
        Reserved,
        PaymentSucceeded,
        PaymentDeclined,
        // The outcome of the payment was unknown and the background reconciliation found it out.
        PaymentReconciled,
        PaymentNotReceived,
        Manual,
        ChannelBooking,
        ChannelCancelled,
        // The consistency monitor repeats the current state for a partner that has missed an event.
        Repair
    }

    public static class OrderEventTypes
    {
        public static string For(OrderStatus status) => status switch
        {
            OrderStatus.PendingPayment => EventTypes.OrderReserved,
            OrderStatus.Awaiting or OrderStatus.Active => EventTypes.OrderConfirmed,
            OrderStatus.Completed => EventTypes.OrderCompleted,
            OrderStatus.Closed => EventTypes.OrderClosed,
            _ => throw new ArgumentOutOfRangeException(nameof(status), status, "Unknown order status.")
        };
    }
}
