using System.Text.Json;
using Application.Consistency;
using Microsoft.Extensions.Logging;
using Shared.Messaging.RabbitMq;

namespace Infrastructure.Consistency
{
    /// <summary>Gathers what this system knows about a discrepancy.</summary>
    public class EvidenceCollector(ApplicationDbContext context, QueueInspector queues, TimeProvider time, ILogger<EvidenceCollector> logger)
    {
        private const int MaxEvents = 12;

        public async Task<DiscrepancyEvidence> CollectAsync(Discrepancy discrepancy, CancellationToken token = default)
        {
            var now = time.GetUtcNow();

            var order = discrepancy.OrderId is null && discrepancy.ReservationId is null ? null : await context.Orders.AsNoTracking()
                .FirstOrDefaultAsync(o => o.Id == discrepancy.OrderId || (discrepancy.ReservationId != null && o.ChannelReservationId == discrepancy.ReservationId), token);

            var competing = await context.Orders.AsNoTracking()
                .Where(o => o.HotelId == discrepancy.HotelId && o.RoomNumber == discrepancy.RoomNumber &&
                            OrderStatuses.HoldingRoom.Contains(o.Status) && o.CheckIn < discrepancy.CheckOut && o.CheckOut > discrepancy.CheckIn)
                .Where(o => order == null || o.Id != order.Id)
                .FirstOrDefaultAsync(token);

            var report = discrepancy.PartnerName is null ? null
                : await context.PartnerStatuses.AsNoTracking().FirstOrDefaultAsync(s => s.PartnerName == discrepancy.PartnerName, token);

            return new DiscrepancyEvidence(
                discrepancy.Type, discrepancy.Description, discrepancy.SiteState, discrepancy.OtherState, discrepancy.PartnerName,
                now - discrepancy.FirstSeenAt, discrepancy.AutoAttempts,
                order is null ? null : $"No. {order.Id}, {order.Status}, created {(now - order.CreatedAt).TotalHours:0.#} hours ago by {Seller(order)}",
                competing is null ? null : $"order No. {competing.Id}, {competing.Status}, made by {Seller(competing)}",
                await GetEvents(discrepancy, order, now, token),
                report is null ? null : now - report.ReportedAt,
                await GetFailedMessages(discrepancy, token));
        }

        private static string Seller(Order order) => order.PartnerName ?? "the site";

        private async Task<List<EvidenceEvent>> GetEvents(Discrepancy discrepancy, Order? order, DateTimeOffset now, CancellationToken token)
        {
            // The payload is JSON text written by MessageJson.
            var byOrder = order is not null || discrepancy.OrderId is not null ? $"%\"orderId\":{order?.Id ?? discrepancy.OrderId},%" : null;
            var byReservation = discrepancy.ReservationId is Guid id ? $"%\"{id}\"%" : null;

            if (byOrder is null && byReservation is null) return [];

            var messages = await context.OutboxMessages.AsNoTracking()
                .Where(m => m.Type.StartsWith("order.") || m.Type.StartsWith("channel."))
                .Where(m => (byOrder != null && EF.Functions.Like(m.Payload, byOrder)) || (byReservation != null && EF.Functions.Like(m.Payload, byReservation)))
                .OrderByDescending(m => m.Id).Take(MaxEvents).ToListAsync(token);

            return messages.OrderBy(m => m.Id)
                .Select(m => new EvidenceEvent(m.Type, Details(m.Payload), now - m.OccurredAt, m.ProcessedAt is DateTimeOffset sent ? now - sent : null))
                .ToList();
        }

        private static string Details(string payload)
        {
            using var json = JsonDocument.Parse(payload);
            var parts = new[] { "status", "reason" }.Select(name => json.RootElement.TryGetProperty(name, out var value) ? $"{name} {value}" : null);
            var text = string.Join(", ", parts.Where(p => p is not null));
            return text.Length == 0 ? "no details" : text;
        }

        private async Task<List<string>> GetFailedMessages(Discrepancy discrepancy, CancellationToken token)
        {
            try
            {
                var states = await queues.GetStateAsync(token);

                return states
                    .Where(q => !q.Name.EndsWith(".inbound") || q.Name == $"{discrepancy.PartnerName}.inbound")
                    .Where(q => q.Name != RabbitMqTopology.Notifications.Name)
                    .SelectMany(q => q.DeadMessages.Select(m => $"{q.Name}: {m.Type}, error: {m.Error}"))
                    .ToList();
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                logger.LogWarning("The queues are not available for the analysis: {Error}", ex.Message);
                return ["RabbitMQ is not available now, so the failed messages are unknown"];
            }
        }
    }
}
