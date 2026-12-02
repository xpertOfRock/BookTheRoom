namespace Application.Consistency
{
    /// <summary>Finds discrepancies and repairs those that can be repaired safely.</summary>
    public interface IConsistencyAuditor
    {
        /// <summary>Asks all partners to report their state. The reports arrive as messages.</summary>
        Task RequestAuditAsync(CancellationToken token = default);

        /// <summary>Runs inside the transaction of the message handler.</summary>
        Task ProcessReportAsync(PartnerState state, CancellationToken token = default);

        /// <summary>Compares recent orders of the site with the payment provider.</summary>
        Task AuditPaymentsAsync(CancellationToken token = default);
    }

    /// <summary>What an administrator sees and does.</summary>
    public interface IConsistencyService
    {
        Task<ConsistencyOverview> GetOverviewAsync(CancellationToken token = default);

        /// <summary>Null on success, otherwise the reason why the action is not possible.</summary>
        Task<string?> ApplyAsync(int discrepancyId, DiscrepancyAction action, string administrator, CancellationToken token = default);
    }

    public sealed record ConsistencyOverview(
        List<DiscrepancyView> Discrepancies,
        List<PartnerView> Partners,
        int OutboxPending,
        DateTimeOffset? OutboxOldestAt,
        List<PartnerOrderView> PartnerOrders);

    public sealed record DiscrepancyView(
        int Id, string Type, string Status, string? Partner, int? OrderId, Guid? ReservationId,
        string? HotelName, int RoomNumber, DateTimeOffset CheckIn, DateTimeOffset CheckOut,
        string Description, string SiteState, string OtherState,
        DateTimeOffset FirstSeenAt, DateTimeOffset LastSeenAt, DateTimeOffset? ResolvedAt,
        int AutoAttempts, bool NeedsAdmin, string? LastAction, DateTimeOffset? LastActionAt, string? LastActionBy,
        List<string> Actions);

    public sealed record PartnerView(string Name, DateTimeOffset? ReportedAt, bool IsSilent, int Reservations, int Blocks);

    public sealed record PartnerOrderView(int Id, string Partner, string HotelName, int RoomNumber, DateTimeOffset CheckIn, DateTimeOffset CheckOut);
}
