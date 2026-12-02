using Application.Messaging;
using Shared.Messaging;
using Shared.Messaging.RabbitMq;

namespace Infrastructure.Consistency
{
    /// <summary>
    /// Breaks the data on purpose, bypassing the outbox, to demonstrate and measure the monitor.
    /// The API exposes it only in the Development environment.
    /// </summary>
    public class FaultInjector(ApplicationDbContext context, IOrderTransitionService transitions, TimeProvider time)
    {
        // Not a real partner; also keeps these bookings out of the payment audit.
        public const string DemoPartner = "fault-demo";

        /// <summary>The site loses an order that a partner has sold.</summary>
        public async Task<bool> LoseOrderAsync(int orderId, CancellationToken token = default) =>
            await PartnerOrders(orderId).ExecuteDeleteAsync(token) == 1;

        /// <summary>The order is closed, but nobody is told about it.</summary>
        public async Task<bool> CloseSilentlyAsync(int orderId, CancellationToken token = default) =>
            await PartnerOrders(orderId).ExecuteUpdateAsync(e => e.SetProperty(o => o.Status, OrderStatus.Closed), token) == 1;

        private IQueryable<Order> PartnerOrders(int orderId) => context.Orders
            .Where(o => o.Id == orderId && o.ChannelReservationId != null && OrderStatuses.HoldingRoom.Contains(o.Status));

        /// <summary>A booking on the site that the partners never hear about.</summary>
        public async Task<bool> BookSilentlyAsync(CancellationToken token = default)
        {
            var checkIn = new DateTimeOffset(time.GetUtcNow().UtcDateTime.Date, TimeSpan.Zero).AddDays(30);
            var checkOut = checkIn.AddDays(2);

            var room = await context.Rooms.AsNoTracking()
                .Where(r => !context.Orders.Any(o => o.HotelId == r.HotelId && o.RoomNumber == r.Number &&
                    OrderStatuses.HoldingRoom.Contains(o.Status) && o.CheckIn < checkOut && o.CheckOut > checkIn))
                .OrderBy(r => r.HotelId).ThenBy(r => r.Number)
                .FirstOrDefaultAsync(token);

            if (room is null) return false;

            context.Orders.Add(new Order
            {
                HotelId = room.HotelId, RoomNumber = room.Number, FirstName = "Fault", LastName = "Demo",
                CheckIn = checkIn, CheckOut = checkOut, CreatedAt = time.GetUtcNow(), OverallPrice = room.Price * 2,
                Status = OrderStatus.Awaiting, PartnerName = DemoPartner
            });
            await context.SaveChangesAsync(token);
            return true;
        }

        /// <summary>A message that can't be processed: it ends up in the dead-letter queue after all retries.</summary>
        public async Task SendBrokenMessageAsync(CancellationToken token = default)
        {
            context.AddToOutbox(EventTypes.ChannelReservationCancelled, new ChannelReservationCancelled(DemoPartner, Guid.NewGuid()));
            await context.SaveChangesAsync(token);
        }

        /// <summary>Cancels the bookings made by BookSilentlyAsync, this time properly.</summary>
        public async Task RemoveDemoBookingsAsync(CancellationToken token = default)
        {
            var orders = await context.Orders.AsNoTracking()
                .Where(o => o.PartnerName == DemoPartner && OrderStatuses.HoldingRoom.Contains(o.Status)).ToListAsync(token);

            foreach (var order in orders)
                await transitions.TryTransitionAsync(order.Id, order.Status, OrderStatus.Closed, OrderChangeReason.Manual, token);
        }
    }
}
