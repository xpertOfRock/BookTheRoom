namespace Shared.Messaging
{
    /// <summary>
    /// Names of the events exchanged by the services, also used as RabbitMQ routing keys.
    /// Payload types are not shared on purpose: each service declares only the fields it reads.
    /// </summary>
    public static class EventTypes
    {
        // Published by BookTheRoom, the owner of the rooms.
        public const string OrderReserved = "order.reserved";
        public const string OrderConfirmed = "order.confirmed";
        public const string OrderCompleted = "order.completed";
        public const string OrderClosed = "order.closed";
        public const string InventorySnapshot = "inventory.snapshot";
        public const string ChannelReservationRejected = "channel.reservation.rejected";

        // Published by the partner channel.
        public const string ChannelReservationRequested = "channel.reservation.requested";
        public const string ChannelReservationCancelled = "channel.reservation.cancelled";
        public const string ChannelSyncRequested = "channel.sync.requested";
    }
}
