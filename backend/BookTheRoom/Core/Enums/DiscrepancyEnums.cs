namespace Core.Enums
{
    // All enums here are stored as int: append new values at the end, never reorder.

    public enum DiscrepancyType
    {
        // The partner has sold the room, but there is no order for it here.
        ReservationWithoutOrder,
        // Both sides know the booking, but in different states.
        ReservationOutdated,
        // The partner has been waiting for an answer for too long.
        RequestNotAnswered,
        // The partner doesn't sell a room that is free here.
        StaleBlock,
        // The partner may sell a room that is occupied here.
        MissingBlock,
        PaidButClosed,
        ConfirmedButUnpaid
    }

    public enum DiscrepancyStatus
    {
        // Seen once: probably an event that is still on its way.
        Suspected,
        Open,
        Resolved,
        // An administrator decided to leave it as it is.
        Ignored
    }

    /// <summary>The complete list of what can be done about a discrepancy. There are no other repairs.</summary>
    public enum DiscrepancyAction
    {
        // Publish the current state of the order once more.
        ResendOrderState,
        // Ask the partner to send its request again. Creates the missing order if the room is still free.
        AskPartnerToRepeat,
        // Tell the partner that its reservation is not valid.
        RejectReservation,
        // Void or refund the payment of a closed order.
        RefundPayment,
        // Close an order that has not been paid.
        CloseOrder,
        Ignore
    }
}
