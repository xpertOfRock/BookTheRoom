using Application.Consistency;
using Application.Messaging;
using Shared.Messaging;
using Shared.Messaging.RabbitMq;

namespace Infrastructure.Consistency
{
    /// <summary>Repairs made by messages. They are only added to the outbox; the caller saves the changes.</summary>
    public class DiscrepancyRepair(ApplicationDbContext context)
    {
        public async Task SendAsync(Discrepancy discrepancy, DiscrepancyAction action, CancellationToken token)
        {
            switch (action)
            {
                case DiscrepancyAction.ResendOrderState:
                    await ResendOrderState(discrepancy, token);
                    break;

                case DiscrepancyAction.AskPartnerToRepeat:
                    context.AddToOutbox(EventTypes.ChannelReservationResendRequested,
                        new ChannelReservationResendRequested(discrepancy.PartnerName!, discrepancy.ReservationId!.Value));
                    break;

                case DiscrepancyAction.RejectReservation:
                    context.AddToOutbox(EventTypes.ChannelReservationRejected,
                        new ChannelReservationRejected(discrepancy.ReservationId!.Value, "Cancelled by BookTheRoom."));
                    break;

                default:
                    throw new ArgumentOutOfRangeException(nameof(action), action, "This action is not a message.");
            }
        }

        private async Task ResendOrderState(Discrepancy discrepancy, CancellationToken token)
        {
            var order = await context.Orders.AsNoTracking().FirstOrDefaultAsync(o => o.Id == discrepancy.OrderId, token);

            // The partner blocks a room for an order that doesn't exist at all: announce it as closed.
            var orderEvent = order is not null
                ? OrderEvent.From(order, order.Status, OrderChangeReason.Repair)
                : new OrderEvent(discrepancy.OrderId!.Value, discrepancy.HotelId, discrepancy.RoomNumber,
                    discrepancy.CheckIn, discrepancy.CheckOut, OrderStatus.Closed, OrderChangeReason.Repair);

            context.AddToOutbox(OrderEventTypes.For(orderEvent.Status), orderEvent);
        }
    }
}
