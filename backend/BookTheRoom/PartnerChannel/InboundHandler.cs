using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Shared.Messaging;
using Shared.Messaging.RabbitMq;

namespace PartnerChannel
{
    /// <summary>
    /// Applies events of BookTheRoom to the local copy. Runs inside the inbox transaction.
    /// Events may arrive late or out of order (a failed one is retried after newer ones),
    /// therefore every change of an order is applied only if its Sequence is greater than the stored one.
    /// </summary>
    public class InboundHandler(ChannelDbContext context, TimeProvider time, IOptions<PartnerSettings> partner) : IMessageHandler
    {
        private readonly string _partner = partner.Value.Name;

        public Task HandleAsync(MessageEnvelope message, CancellationToken token = default) => message.Type switch
        {
            EventTypes.OrderReserved or EventTypes.OrderConfirmed or EventTypes.OrderCompleted or EventTypes.OrderClosed
                => ApplyOrder(message, MessageJson.Deserialize<OrderChanged>(message.Payload), token),
            EventTypes.ChannelReservationRejected => ApplyRejection(MessageJson.Deserialize<ReservationRejected>(message.Payload), token),
            EventTypes.InventorySnapshot => ApplySnapshot(message, MessageJson.Deserialize<InventorySnapshot>(message.Payload), token),
            EventTypes.ChannelReservationResendRequested => Resend(MessageJson.Deserialize<ReservationResendRequested>(message.Payload), token),
            EventTypes.PartnerAuditRequested => ReportState(token),
            _ => throw new InvalidOperationException($"Unexpected message type '{message.Type}'.")
        };

        private async Task ApplyOrder(MessageEnvelope message, OrderChanged order, CancellationToken token)
        {
            if (order.ChannelReservationId is Guid reservationId &&
                await LockReservation(reservationId, token) is Reservation reservation)
            {
                if (message.Sequence <= reservation.Sequence) return;

                reservation.Sequence = message.Sequence;
                reservation.OrderId = order.OrderId;
                reservation.UpdatedAt = time.GetUtcNow();
                reservation.Status = message.Type switch
                {
                    EventTypes.OrderClosed => ReservationStatus.Cancelled,
                    EventTypes.OrderCompleted => ReservationStatus.Completed,
                    // A cancellation that is on its way must not be undone by an earlier confirmation.
                    _ when reservation.Status == ReservationStatus.Cancelling => ReservationStatus.Cancelling,
                    _ => ReservationStatus.Confirmed
                };
                return;
            }

            var (checkIn, checkOut) = Days(order);
            var released = message.Type is EventTypes.OrderClosed or EventTypes.OrderCompleted;

            await context.Database.ExecuteSqlInterpolatedAsync($"""
                INSERT INTO "Blocks" ("OrderId", "HotelId", "RoomNumber", "CheckIn", "CheckOut", "IsReleased", "Sequence")
                VALUES ({order.OrderId}, {order.HotelId}, {order.RoomNumber}, {checkIn}, {checkOut}, {released}, {message.Sequence})
                ON CONFLICT ("OrderId") DO UPDATE SET
                    "HotelId" = EXCLUDED."HotelId", "RoomNumber" = EXCLUDED."RoomNumber",
                    "CheckIn" = EXCLUDED."CheckIn", "CheckOut" = EXCLUDED."CheckOut",
                    "IsReleased" = EXCLUDED."IsReleased", "Sequence" = EXCLUDED."Sequence"
                WHERE "Blocks"."Sequence" < EXCLUDED."Sequence"
                """, token);
        }

        private async Task ApplyRejection(ReservationRejected rejection, CancellationToken token)
        {
            var reservation = await LockReservation(rejection.ReservationId, token);

            // Compensation: the sale is undone and the dates are free again in this channel. Also for a confirmed
            // one: BookTheRoom rejects a reservation only when it has no order for it, whatever we believe.
            if (reservation is null || !Reservation.HoldingRoom.Contains(reservation.Status)) return;

            reservation.Status = ReservationStatus.Rejected;
            reservation.RejectionReason = rejection.Reason;
            reservation.UpdatedAt = time.GetUtcNow();
        }

        private async Task Resend(ReservationResendRequested request, CancellationToken token)
        {
            // Every partner receives the message.
            if (request.Partner != _partner) return;

            var reservation = await context.Reservations.AsNoTracking().FirstOrDefaultAsync(r => r.Id == request.ReservationId, token);

            if (reservation is null) return;

            if (reservation.Status == ReservationStatus.Cancelling)
                context.AddToOutbox(EventTypes.ChannelReservationCancelled, new ReservationCancelled(_partner, reservation.Id));
            else if (Reservation.HoldingRoom.Contains(reservation.Status))
                context.AddToOutbox(EventTypes.ChannelReservationRequested, new ReservationRequested(
                    _partner, reservation.Id, reservation.HotelId, reservation.RoomNumber, reservation.CheckIn, reservation.CheckOut, reservation.GuestName));
        }

        private async Task ReportState(CancellationToken token)
        {
            var now = time.GetUtcNow();
            var today = DateOnly.FromDateTime(now.UtcDateTime);

            var reservations = await context.Reservations.Where(r => r.CheckOut > today)
                .Select(r => new ReportedReservation(r.Id, r.HotelId, r.RoomNumber, r.CheckIn, r.CheckOut, r.Status, r.UpdatedAt))
                .ToListAsync(token);

            var blocks = await context.Blocks.Where(b => !b.IsReleased && b.CheckOut > today)
                .Select(b => new ReportedBlock(b.OrderId, b.HotelId, b.RoomNumber, b.CheckIn, b.CheckOut))
                .ToListAsync(token);

            var maxSequence = Math.Max(
                await context.SyncStates.MaxAsync(s => s.SnapshotSequence, token),
                Math.Max(
                    await context.Reservations.MaxAsync(r => (long?)r.Sequence, token) ?? 0,
                    await context.Blocks.MaxAsync(b => (long?)b.Sequence, token) ?? 0));

            context.AddToOutbox(EventTypes.PartnerStateReported, new StateReported(_partner, now, maxSequence, reservations, blocks));
        }

        private async Task ApplySnapshot(MessageEnvelope message, InventorySnapshot snapshot, CancellationToken token)
        {
            // Lock the row, so that two snapshots can't be applied at once.
            var state = await context.SyncStates.FromSqlRaw("""SELECT * FROM "SyncStates" WHERE "Id" = 1 FOR UPDATE""").SingleAsync(token);

            if (message.Sequence <= state.SnapshotSequence) return;

            state.SnapshotSequence = message.Sequence;
            state.SyncedAt = time.GetUtcNow();

            var rooms = await context.Rooms.ToDictionaryAsync(r => (r.HotelId, r.Number), token);

            foreach (var room in rooms.Values) room.IsActive = false;

            foreach (var source in snapshot.Rooms)
            {
                if (!rooms.TryGetValue((source.HotelId, source.Number), out var room))
                {
                    room = new ChannelRoom { HotelId = source.HotelId, Number = source.Number };
                    context.Rooms.Add(room);
                }

                (room.HotelName, room.City, room.Name, room.Price, room.IsActive) =
                    (source.HotelName, source.City, source.Name, source.Price, true);
            }

            // Only orders this channel has never heard of (made before it was connected). Known ones are
            // governed by their own events, which may be newer than the snapshot: hence DO NOTHING.
            var own = (await context.Reservations.Select(r => r.Id).ToListAsync(token)).ToHashSet();

            foreach (var order in snapshot.Occupancies.Where(o => o.ChannelReservationId is not Guid id || !own.Contains(id)))
            {
                var (checkIn, checkOut) = Days(order);

                await context.Database.ExecuteSqlInterpolatedAsync($"""
                    INSERT INTO "Blocks" ("OrderId", "HotelId", "RoomNumber", "CheckIn", "CheckOut", "IsReleased", "Sequence")
                    VALUES ({order.OrderId}, {order.HotelId}, {order.RoomNumber}, {checkIn}, {checkOut}, false, 0)
                    ON CONFLICT ("OrderId") DO NOTHING
                    """, token);
            }
        }

        private Task<Reservation?> LockReservation(Guid id, CancellationToken token) => context.Reservations
            .FromSqlInterpolated($"""SELECT * FROM "Reservations" WHERE "Id" = {id} FOR UPDATE""")
            .SingleOrDefaultAsync(token);

        // Orders are stored with a time, the channel sells whole days: round outwards.
        private static (DateOnly CheckIn, DateOnly CheckOut) Days(OrderChanged order)
        {
            var checkOut = order.CheckOut.UtcDateTime;
            var lastDay = DateOnly.FromDateTime(checkOut);

            return (DateOnly.FromDateTime(order.CheckIn.UtcDateTime), checkOut.TimeOfDay == TimeSpan.Zero ? lastDay : lastDay.AddDays(1));
        }
    }
}
