using Application.Consistency;
using Application.Messaging;
using Microsoft.Extensions.Options;
using Shared.Messaging.RabbitMq;

namespace Infrastructure.Consistency
{
    public class ConsistencyService(
        ApplicationDbContext context,
        DiscrepancyRepair repair,
        IOrderTransitionService transitions,
        IPaymentService payments,
        IOptions<RabbitMqSettings> messaging,
        TimeProvider time) : IConsistencyService
    {
        private const int HistorySize = 50;
        // Reports come every minute.
        private static readonly TimeSpan SilenceLimit = TimeSpan.FromMinutes(3);

        public async Task<ConsistencyOverview> GetOverviewAsync(CancellationToken token = default)
        {
            var now = time.GetUtcNow();

            var unresolved = await context.Discrepancies.AsNoTracking()
                .Where(d => d.Status != DiscrepancyStatus.Resolved).OrderByDescending(d => d.FirstSeenAt).ToListAsync(token);
            var resolved = await context.Discrepancies.AsNoTracking()
                .Where(d => d.Status == DiscrepancyStatus.Resolved).OrderByDescending(d => d.ResolvedAt).Take(HistorySize).ToListAsync(token);

            var hotels = await context.Hotels.AsNoTracking().Select(h => new { h.Id, h.Name }).ToDictionaryAsync(h => h.Id, h => h.Name, token);
            var statuses = await context.PartnerStatuses.AsNoTracking().ToDictionaryAsync(s => s.PartnerName, token);
            var pending = context.OutboxMessages.Where(m => m.ProcessedAt == null);

            var partnerOrders = await context.Orders.AsNoTracking()
                .Where(o => o.ChannelReservationId != null && OrderStatuses.HoldingRoom.Contains(o.Status) && o.CheckOut > now)
                .OrderByDescending(o => o.Id).Take(20).ToListAsync(token);

            return new ConsistencyOverview(
                unresolved.Concat(resolved).Select(d => ToView(d, hotels.GetValueOrDefault(d.HotelId))).ToList(),
                messaging.Value.Partners.Select(name =>
                {
                    var status = statuses.GetValueOrDefault(name);
                    return new PartnerView(name, status?.ReportedAt, status is null || now - status.ReportedAt > SilenceLimit,
                        status?.Reservations ?? 0, status?.Blocks ?? 0);
                }).ToList(),
                await pending.CountAsync(token),
                await pending.MinAsync(m => (DateTimeOffset?)m.OccurredAt, token),
                partnerOrders.Select(o => new PartnerOrderView(o.Id, o.PartnerName ?? "", hotels.GetValueOrDefault(o.HotelId) ?? "", o.RoomNumber, o.CheckIn, o.CheckOut)).ToList());
        }

        public async Task<string?> ApplyAsync(int discrepancyId, DiscrepancyAction action, string administrator, CancellationToken token = default)
        {
            var discrepancy = await context.Discrepancies.FirstOrDefaultAsync(d => d.Id == discrepancyId, token);

            if (discrepancy is null) return "There is no such discrepancy.";
            if (discrepancy.Status != DiscrepancyStatus.Open) return "This discrepancy has already been dealt with.";
            if (!ConsistencyRules.AllowedActions(discrepancy.Type).Contains(action)) return "This action is not possible for this kind of discrepancy.";

            var error = action switch
            {
                DiscrepancyAction.Ignore => null,
                DiscrepancyAction.RefundPayment => await Refund(discrepancy, token),
                DiscrepancyAction.CloseOrder => await CloseOrder(discrepancy, token),
                _ => await Send(discrepancy, action, token)
            };

            if (error is not null) return error;

            // The discrepancy stays open until an audit proves that the action has helped.
            if (action == DiscrepancyAction.Ignore) discrepancy.Status = DiscrepancyStatus.Ignored;
            (discrepancy.LastAction, discrepancy.LastActionAt, discrepancy.LastActionBy) = (action, time.GetUtcNow(), administrator);

            await context.SaveChangesAsync(token);
            return null;
        }

        private async Task<string?> Send(Discrepancy discrepancy, DiscrepancyAction action, CancellationToken token)
        {
            await repair.SendAsync(discrepancy, action, token);
            return null;
        }

        private async Task<string?> Refund(Discrepancy discrepancy, CancellationToken token)
        {
            var order = await context.Orders.AsNoTracking().FirstOrDefaultAsync(o => o.Id == discrepancy.OrderId, token);

            // It may have been reopened since the last audit.
            if (order is not { Status: OrderStatus.Closed }) return "Only the payment of a closed order can be refunded.";

            return await payments.RefundAsync(order.Id.ToString(), order.CreatedAt)
                ? null
                : "Braintree has not accepted the refund. Check the transaction in its control panel.";
        }

        private async Task<string?> CloseOrder(Discrepancy discrepancy, CancellationToken token)
        {
            var order = await context.Orders.AsNoTracking().FirstOrDefaultAsync(o => o.Id == discrepancy.OrderId, token);

            if (order is null || !OrderStatuses.HoldingRoom.Contains(order.Status)) return "The order is not active anymore.";

            return await transitions.TryTransitionAsync(order.Id, order.Status, OrderStatus.Closed, OrderChangeReason.Manual, token)
                ? null
                : "The order was changed by somebody else. Try again.";
        }

        private static DiscrepancyView ToView(Discrepancy d, string? hotelName)
        {
            var isOpen = d.Status == DiscrepancyStatus.Open;
            var needsAdmin = isOpen && (ConsistencyRules.AutomaticRepair(d.Type) is null || d.AutoAttempts >= ConsistencyAuditor.MaxAutoAttempts);

            return new DiscrepancyView(d.Id, d.Type.ToString(), d.Status.ToString(), d.PartnerName, d.OrderId, d.ReservationId,
                hotelName, d.RoomNumber, d.CheckIn, d.CheckOut, d.Description, d.SiteState, d.OtherState,
                d.FirstSeenAt, d.LastSeenAt, d.ResolvedAt, d.AutoAttempts, needsAdmin,
                d.LastAction?.ToString(), d.LastActionAt, d.LastActionBy,
                isOpen ? ConsistencyRules.AllowedActions(d.Type).Select(a => a.ToString()).ToList() : []);
        }
    }
}
