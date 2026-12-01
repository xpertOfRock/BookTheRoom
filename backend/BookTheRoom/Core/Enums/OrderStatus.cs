namespace Core.Enums
{
    // Stored as int: append new values at the end, never reorder.
    public enum OrderStatus
    {
        Active,
        Awaiting,
        Completed,
        Closed,
        // Room is reserved, payment is not confirmed yet. Becomes Awaiting after a successful
        // payment or Closed if the payment fails / is not confirmed in time.
        PendingPayment
    }

    public static class OrderStatuses
    {
        // Orders in these statuses occupy the room for their dates. Must stay in sync with the
        // WHERE clause of the EX_Orders_NoOverlappingBookings exclusion constraint.
        public static readonly OrderStatus[] HoldingRoom =
        {
            OrderStatus.Active,
            OrderStatus.Awaiting,
            OrderStatus.PendingPayment
        };
    }
}
