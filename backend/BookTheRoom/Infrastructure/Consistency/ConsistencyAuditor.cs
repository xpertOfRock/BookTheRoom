using Application.Consistency;
using Microsoft.Extensions.Logging;
using Shared.Messaging;
using Shared.Messaging.RabbitMq;

namespace Infrastructure.Consistency
{
    public class ConsistencyAuditor(
        ApplicationDbContext context,
        IPaymentService payments,
        DiscrepancyRepair repair,
        TimeProvider time,
        ILogger<ConsistencyAuditor> logger) : IConsistencyAuditor
    {
        // A difference must survive this long to count: until then it may be an event that is still on its way.
        public static readonly TimeSpan Grace = TimeSpan.FromSeconds(40);
        public const int MaxAutoAttempts = 3;

        // Payments are compared after the reconciliation of PendingPayment orders (15 min) has done its work.
        private static readonly TimeSpan PaymentSettleTime = TimeSpan.FromMinutes(20);
        private static readonly TimeSpan PaymentWindow = TimeSpan.FromHours(24);

        public async Task RequestAuditAsync(CancellationToken token = default)
        {
            context.AddToOutbox(EventTypes.PartnerAuditRequested, new PartnerAuditRequested(time.GetUtcNow()));
            await context.SaveChangesAsync(token);
        }

        public async Task ProcessReportAsync(PartnerState state, CancellationToken token = default)
        {
            var status = await context.PartnerStatuses.FindAsync([state.Partner], token);

            // An older report that was retried after a newer one.
            if (status is not null && status.ReportedAt >= state.ReportedAt) return;

            if (status is null)
            {
                status = new PartnerStatus { PartnerName = state.Partner };
                context.PartnerStatuses.Add(status);
            }

            (status.ReportedAt, status.Reservations, status.Blocks) = (state.ReportedAt, state.Reservations.Count, state.Blocks.Count);

            await CatchUpSequence(state.MaxSequence, token);

            var now = time.GetUtcNow();
            var reservationIds = state.Reservations.Select(r => (Guid?)r.Id).ToList();
            var blockedOrderIds = state.Blocks.Select(b => b.OrderId).ToList();

            var orders = await context.Orders.AsNoTracking()
                .Where(o => (OrderStatuses.HoldingRoom.Contains(o.Status) && o.CheckOut > now) ||
                            reservationIds.Contains(o.ChannelReservationId) ||
                            blockedOrderIds.Contains(o.Id))
                .ToListAsync(token);

            var existing = await Unresolved().Where(d => d.PartnerName == state.Partner).ToListAsync(token);

            await Merge(existing, ConsistencyRules.Check(state, orders, now), state.Partner, now, token);
            await context.SaveChangesAsync(token);
        }

        public async Task AuditPaymentsAsync(CancellationToken token = default)
        {
            var now = time.GetUtcNow();
            var existing = await Unresolved().Where(d => d.PartnerName == null).ToListAsync(token);
            var suspects = existing.Select(d => d.OrderId).ToList();

            var orders = await context.Orders.AsNoTracking()
                .Where(o => o.PartnerName == null && // Guests of the partners pay to the partners.
                            (suspects.Contains(o.Id) ||
                             (o.CreatedAt > now - PaymentWindow && o.CreatedAt < now - PaymentSettleTime &&
                              (o.Status == OrderStatus.Closed || o.Status == OrderStatus.Awaiting || o.Status == OrderStatus.Active))))
                .ToListAsync(token);

            var findings = new List<Finding>();
            var compared = new HashSet<int>();

            foreach (var order in orders)
            {
                try
                {
                    var isPaid = await payments.HasSuccessfulTransactionAsync(order.Id.ToString(), order.CreatedAt);

                    compared.Add(order.Id);
                    if (ConsistencyRules.CheckPayment(order, isPaid) is Finding finding) findings.Add(finding);
                }
                catch (Exception ex) when (ex is not OperationCanceledException)
                {
                    // Unknown is not "fine": problems of this order stay as they are until the next audit.
                    logger.LogWarning(ex, "Could not compare the payment of order {OrderId}.", order.Id);
                }
            }

            var deleted = suspects.Where(id => orders.All(o => o.Id != id)).ToHashSet();
            var checkedNow = existing.Where(d => compared.Contains(d.OrderId!.Value) || deleted.Contains(d.OrderId)).ToList();

            await Merge(checkedNow, findings, partner: null, now, token);
            await context.SaveChangesAsync(token);
        }

        private IQueryable<Discrepancy> Unresolved() => context.Discrepancies.Where(d => d.Status != DiscrepancyStatus.Resolved);

        private async Task Merge(List<Discrepancy> existing, List<Finding> findings, string? partner, DateTimeOffset now, CancellationToken token)
        {
            var known = existing.ToDictionary(d => d.Key);

            foreach (var finding in findings)
            {
                // The same booking can be wrong in another way now: that is a new problem.
                if (known.TryGetValue(finding.Key, out var discrepancy) && discrepancy.Type != finding.Type)
                {
                    Resolve(discrepancy, now);
                    // The unique index allows one unresolved problem per key: save the old one first.
                    await context.SaveChangesAsync(token);
                    known.Remove(finding.Key);
                    discrepancy = null;
                }

                if (discrepancy is null)
                {
                    discrepancy = new Discrepancy { Type = finding.Type, Key = finding.Key, PartnerName = partner, FirstSeenAt = now };
                    context.Discrepancies.Add(discrepancy);
                }

                known.Remove(finding.Key);

                (discrepancy.OrderId, discrepancy.ReservationId) = (finding.OrderId, finding.ReservationId);
                (discrepancy.HotelId, discrepancy.RoomNumber) = (finding.HotelId, finding.RoomNumber);
                (discrepancy.CheckIn, discrepancy.CheckOut) = (finding.CheckIn, finding.CheckOut);
                (discrepancy.Description, discrepancy.SiteState, discrepancy.OtherState) = (finding.Description, finding.SiteState, finding.OtherState);
                discrepancy.LastSeenAt = now;

                if (discrepancy.Status == DiscrepancyStatus.Suspected && now - discrepancy.FirstSeenAt >= Grace)
                {
                    discrepancy.Status = DiscrepancyStatus.Open;
                    logger.LogWarning("Discrepancy {Type} ({Key}): {Description}", discrepancy.Type, discrepancy.Key, discrepancy.Description);
                }

                await RepairIfSafe(discrepancy, now, token);
            }

            // Not found anymore.
            foreach (var gone in known.Values) Resolve(gone, now);
        }

        private async Task RepairIfSafe(Discrepancy discrepancy, DateTimeOffset now, CancellationToken token)
        {
            if (discrepancy.Status != DiscrepancyStatus.Open ||
                discrepancy.AutoAttempts >= MaxAutoAttempts ||
                ConsistencyRules.AutomaticRepair(discrepancy.Type) is not DiscrepancyAction action) return;

            // Give the previous message time to have an effect.
            if (discrepancy.LastActionAt is DateTimeOffset last && now - last < Grace) return;

            await repair.SendAsync(discrepancy, action, token);

            discrepancy.AutoAttempts++;
            (discrepancy.LastAction, discrepancy.LastActionAt, discrepancy.LastActionBy) = (action, now, null);
        }

        private void Resolve(Discrepancy discrepancy, DateTimeOffset now)
        {
            // Seen only once: it was an event on its way, not a problem worth keeping.
            if (discrepancy.Status == DiscrepancyStatus.Suspected)
            {
                context.Discrepancies.Remove(discrepancy);
                return;
            }

            discrepancy.Status = DiscrepancyStatus.Resolved;
            discrepancy.ResolvedAt = now;
        }

        /// <summary>
        /// After restoring this database from a backup, event numbers start again from the past, and partners would
        /// ignore all events as old ones. Continue from the greatest number that a partner has seen.
        /// </summary>
        private async Task CatchUpSequence(long maxSequence, CancellationToken token) =>
            await context.Database.ExecuteSqlInterpolatedAsync($"""
                SELECT setval('"OutboxMessages_Id_seq"', {maxSequence}) FROM "OutboxMessages_Id_seq" WHERE last_value < {maxSequence}
                """, token);
    }
}
