namespace Application.Consistency
{
    /// <summary>
    /// A partner's answer to an audit request: everything it believes about bookings that are not over yet.
    /// It travels through the same queues as the events, so it can't overtake the changes it already includes.
    /// </summary>
    public sealed record PartnerState(
        string Partner,
        DateTimeOffset ReportedAt,
        // The greatest event number the partner has applied.
        long MaxSequence,
        List<PartnerReservation> Reservations,
        List<PartnerBlock> Blocks);

    public sealed record PartnerReservation(
        Guid Id, int HotelId, int RoomNumber, DateOnly CheckIn, DateOnly CheckOut,
        PartnerReservationStatus Status, DateTimeOffset UpdatedAt);

    /// <summary>The partner considers the room occupied by this order.</summary>
    public sealed record PartnerBlock(int OrderId, int HotelId, int RoomNumber, DateOnly CheckIn, DateOnly CheckOut);

    public enum PartnerReservationStatus { Pending, Confirmed, Cancelling, Cancelled, Rejected, Completed }

    public sealed record PartnerAuditRequested(DateTimeOffset RequestedAt);

    public sealed record ChannelReservationResendRequested(string Partner, Guid ReservationId);
}
