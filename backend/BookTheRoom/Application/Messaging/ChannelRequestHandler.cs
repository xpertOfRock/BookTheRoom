using Application.Consistency;
using Application.Exceptions;
using Microsoft.Extensions.Logging;

namespace Application.Messaging
{
    /// <summary>
    /// Decides on reservations made by the partners. This database is the single source of truth about
    /// occupancy: the channel's reservation is only a request until an order for it exists here.
    ///
    /// Runs inside the inbox transaction, so the order, the answer and the "message processed" mark are atomic.
    /// For the same reason it must not open its own transaction (IOrderTransitionService does).
    /// </summary>
    public class ChannelRequestHandler(
        IUnitOfWork unitOfWork,
        IInventoryReader inventory,
        IConsistencyAuditor auditor,
        TimeProvider time,
        ILogger<ChannelRequestHandler> logger) : IMessageHandler
    {
        public Task HandleAsync(MessageEnvelope message, CancellationToken token = default) => message.Type switch
        {
            EventTypes.ChannelReservationRequested => Reserve(MessageJson.Deserialize<ChannelReservationRequested>(message.Payload), token),
            EventTypes.ChannelReservationCancelled => Cancel(MessageJson.Deserialize<ChannelReservationCancelled>(message.Payload), token),
            EventTypes.ChannelSyncRequested => SendInventory(token),
            EventTypes.PartnerStateReported => auditor.ProcessReportAsync(MessageJson.Deserialize<PartnerState>(message.Payload), token),
            _ => throw new InvalidOperationException($"Unexpected message type '{message.Type}'.")
        };

        private async Task Reserve(ChannelReservationRequested request, CancellationToken token)
        {
            // Already answered by an order event; possible if the channel re-sends a request under a new MessageId.
            if (await unitOfWork.Orders.GetByChannelReservation(request.ReservationId, token) is not null) return;

            var today = DateOnly.FromDateTime(time.GetUtcNow().UtcDateTime);

            // A check-in in the past is fine: the request may have waited for us overnight, or the partner
            // repeats it for a guest who has already moved in. The partner checks the date when it sells.
            if (request.CheckOut <= today || request.CheckOut <= request.CheckIn)
            {
                Reject(request, "The dates are not valid.");
                return;
            }

            var room = (await unitOfWork.Rooms.GetAllRooms(token))
                .FirstOrDefault(r => r.HotelId == request.HotelId && r.Number == request.RoomNumber);

            if (room is null)
            {
                Reject(request, "The room does not exist anymore.");
                return;
            }

            var order = new Order
            {
                HotelId = request.HotelId,
                RoomNumber = request.RoomNumber,
                FirstName = request.GuestName,
                LastName = string.Empty,
                CheckIn = StartOfDay(request.CheckIn),
                CheckOut = StartOfDay(request.CheckOut),
                CreatedAt = time.GetUtcNow(),
                OverallPrice = room.Price * (request.CheckOut.DayNumber - request.CheckIn.DayNumber),
                // The guest pays to the channel, so there is no payment to wait for.
                Status = OrderStatus.Awaiting,
                PartnerName = request.Partner,
                ChannelReservationId = request.ReservationId
            };

            try
            {
                var added = await unitOfWork.Orders.Add(order, token);

                if (!added.IsSuccess)
                {
                    Reject(request, "The room has already been booked for these dates.");
                    return;
                }

                // EF puts a savepoint before this save: if the exclusion constraint rejects the order,
                // only the insert is undone and the transaction can still store the refusal.
                await unitOfWork.SaveChangesAsync(token);
            }
            catch (ConcurrencyConflictException)
            {
                unitOfWork.DiscardChanges();
                Reject(request, "The room has just been booked for these dates.");
                return;
            }

            unitOfWork.Outbox.Add(OrderEvent.From(order, order.Status, OrderChangeReason.ChannelBooking));

            logger.LogInformation("Reservation {ReservationId} of {Partner} accepted as order {OrderId}.", request.ReservationId, request.Partner, order.Id);
        }

        private async Task Cancel(ChannelReservationCancelled request, CancellationToken token)
        {
            // The channel allows cancelling only confirmed reservations, so the order must exist.
            var order = await unitOfWork.Orders.GetByChannelReservation(request.ReservationId, token)
                ?? throw new InvalidOperationException($"There is no order for channel reservation {request.ReservationId}.");

            // Reservation numbers are visible to all partners in the order events.
            if (order.PartnerName != request.Partner)
                throw new InvalidOperationException($"{request.Partner} tried to cancel a reservation of {order.PartnerName}.");

            // Already closed here: the channel has been (or is being) told by the event of that change.
            if (order.Status is not (OrderStatus.Awaiting or OrderStatus.Active)) return;

            // Throwing on a lost race makes the broker deliver the message again, with the fresh status.
            var closed = await unitOfWork.Orders.TryChangeStatus(order.Id, order.Status, OrderStatus.Closed, token)
                ?? throw new ConcurrencyConflictException($"Order {order.Id} was changed while it was being cancelled.");

            unitOfWork.Outbox.Add(OrderEvent.From(closed, OrderStatus.Closed, OrderChangeReason.ChannelCancelled));
        }

        private async Task SendInventory(CancellationToken token) =>
            unitOfWork.Outbox.Add(EventTypes.InventorySnapshot, await inventory.ReadAsync(token));

        private void Reject(ChannelReservationRequested request, string reason)
        {
            logger.LogInformation("Reservation {ReservationId} of {Partner} rejected: {Reason}", request.ReservationId, request.Partner, reason);
            unitOfWork.Outbox.Add(EventTypes.ChannelReservationRejected, new ChannelReservationRejected(request.ReservationId, reason));
        }

        private static DateTimeOffset StartOfDay(DateOnly day) => new(day.ToDateTime(TimeOnly.MinValue), TimeSpan.Zero);
    }
}
