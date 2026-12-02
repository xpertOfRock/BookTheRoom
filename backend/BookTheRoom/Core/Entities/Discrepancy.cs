using Core.Enums;

namespace Core.Entities
{
    /// <summary>A difference between this system, a partner or the payment provider, found by the consistency monitor.</summary>
    public class Discrepancy
    {
        public int Id { get; set; }
        public DiscrepancyType Type { get; set; }
        public DiscrepancyStatus Status { get; set; }

        // Identity of the problem: the same problem found by the next audit has the same key.
        public string Key { get; set; } = string.Empty;

        // Null for payment problems.
        public string? PartnerName { get; set; }
        public int? OrderId { get; set; }
        public Guid? ReservationId { get; set; }

        public int HotelId { get; set; }
        public int RoomNumber { get; set; }
        public DateTimeOffset CheckIn { get; set; }
        public DateTimeOffset CheckOut { get; set; }

        public string Description { get; set; } = string.Empty;
        // What each side believes.
        public string SiteState { get; set; } = string.Empty;
        public string OtherState { get; set; } = string.Empty;

        public DateTimeOffset FirstSeenAt { get; set; }
        public DateTimeOffset LastSeenAt { get; set; }
        public DateTimeOffset? ResolvedAt { get; set; }

        // Automatic repairs tried so far.
        public int AutoAttempts { get; set; }
        public DiscrepancyAction? LastAction { get; set; }
        public DateTimeOffset? LastActionAt { get; set; }
        // Null when the last action was automatic.
        public string? LastActionBy { get; set; }
    }

    /// <summary>When a partner last reported its state.</summary>
    public class PartnerStatus
    {
        public string PartnerName { get; set; } = string.Empty;
        public DateTimeOffset ReportedAt { get; set; }
        public int Reservations { get; set; }
        public int Blocks { get; set; }
    }
}
