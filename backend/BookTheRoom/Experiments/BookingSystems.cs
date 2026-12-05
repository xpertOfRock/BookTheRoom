using Application.Consistency;
using Application.Exceptions;
using Application.Messaging;
using Core.Entities;
using Core.Enums;
using Infrastructure;
using Infrastructure.Consistency;
using Infrastructure.Data.Repositories;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using PartnerChannel;
using Shared.Messaging;
using Shared.Messaging.RabbitMq;

namespace Experiments
{
    public sealed record Stay(int Room, DateOnly CheckIn, DateOnly CheckOut);

    /// <summary>One way to build the same distributed booking system.</summary>
    public interface IBookingSystem
    {
        Task SellOnSiteAsync(Stay stay);
        Task SellAtPartnerAsync(string partner, Stay stay);
        Task CancelOnSiteAsync();
        Task CancelAtPartnerAsync(string partner);
        /// <summary>Waits until every message has been sent and processed.</summary>
        Task SettleAsync();
        int LostMessages { get; }
    }

    internal static class Days
    {
        public static DateTimeOffset Start(DateOnly day) => new(day.ToDateTime(TimeOnly.MinValue), TimeSpan.Zero);
        public static DateOnly Of(DateTimeOffset moment) => DateOnly.FromDateTime(moment.UtcDateTime);
    }

    /// <summary>
    /// The usual first version: every system checks its own copy, confirms the sale to the guest at once and then
    /// tells the others. No constraints, no outbox, no inbox, no event numbers.
    /// </summary>
    public sealed class NaiveSystem : IBookingSystem
    {
        private sealed record Sold(Guid Id, int HotelId, int RoomNumber, DateOnly CheckIn, DateOnly CheckOut);
        private sealed record Cancelled(Guid Id);

        private readonly Stores _stores;
        private readonly Network _network;
        private readonly Chance _chance;
        private readonly double _faultProbability;
        private int _lost;

        public NaiveSystem(Stores stores, Network network, Chance chance, double faultProbability)
        {
            (_stores, _network, _chance, _faultProbability) = (stores, network, chance, faultProbability);
            network.Connect("main", HandleOnSite);
            foreach (var partner in Stores.Partners) network.Connect(partner, m => HandleAtPartner(partner, m));
        }

        public int LostMessages => _lost;

        private void Publish(string type, object payload, params string[] receivers)
        {
            // The process dies after the commit, but before the message is sent.
            if (_chance.Happens(_faultProbability)) { Interlocked.Increment(ref _lost); return; }

            var message = new MessageEnvelope(Guid.NewGuid(), 0, type, DateTimeOffset.UtcNow, MessageJson.Serialize(payload));
            foreach (var receiver in receivers) _network.Send(receiver, message);
        }

        private void PublishOrder(Order order) =>
            Publish(OrderEventTypes.For(order.Status), OrderEvent.From(order, order.Status, OrderChangeReason.Manual), Stores.Partners);

        public async Task SellOnSiteAsync(Stay stay)
        {
            await using var context = _stores.Main();
            var (from, to) = (Days.Start(stay.CheckIn), Days.Start(stay.CheckOut));

            if (await context.Orders.AnyAsync(o => o.RoomNumber == stay.Room && OrderStatuses.HoldingRoom.Contains(o.Status) && o.CheckIn < to && o.CheckOut > from)) return;

            var order = NewOrder(_stores.HotelId, stay, null);
            context.Orders.Add(order);
            await context.SaveChangesAsync();
            PublishOrder(order);
        }

        public async Task SellAtPartnerAsync(string partner, Stay stay)
        {
            await using var context = _stores.Partner(partner);

            if (!await FreeRooms(context, stay).AnyAsync(r => r.Number == stay.Room)) return;

            var now = DateTimeOffset.UtcNow;
            var reservation = new Reservation
            {
                Id = Guid.NewGuid(), HotelId = _stores.HotelId, RoomNumber = stay.Room, GuestName = "-", CheckIn = stay.CheckIn, CheckOut = stay.CheckOut,
                Status = ReservationStatus.Confirmed, CreatedAt = now, UpdatedAt = now
            };
            context.Reservations.Add(reservation);
            await context.SaveChangesAsync();

            Publish("sold", new Sold(reservation.Id, reservation.HotelId, stay.Room, stay.CheckIn, stay.CheckOut), "main");
        }

        public async Task CancelOnSiteAsync()
        {
            await using var context = _stores.Main();
            var order = await PickSiteOrder(context, _chance);
            if (order is null) return;

            order.Status = OrderStatus.Closed;
            await context.SaveChangesAsync();
            PublishOrder(order);
        }

        public async Task CancelAtPartnerAsync(string partner)
        {
            await using var context = _stores.Partner(partner);
            var reservation = await PickReservation(context, _chance);
            if (reservation is null) return;

            reservation.Status = ReservationStatus.Cancelled;
            await context.SaveChangesAsync();
            Publish("cancelled", new Cancelled(reservation.Id), "main");
        }

        private async Task HandleOnSite(MessageEnvelope message)
        {
            await using var context = _stores.Main();
            Order? order;

            if (message.Type == "sold")
            {
                var sold = MessageJson.Deserialize<Sold>(message.Payload);
                // The partner's guest already has a confirmation, so there is nothing to refuse.
                order = NewOrder(sold.HotelId, new Stay(sold.RoomNumber, sold.CheckIn, sold.CheckOut), sold.Id);
                context.Orders.Add(order);
            }
            else
            {
                var id = MessageJson.Deserialize<Cancelled>(message.Payload).Id;
                order = await context.Orders.FirstOrDefaultAsync(o => o.ChannelReservationId == id);
                if (order is null) return;
                order.Status = OrderStatus.Closed;
            }

            await context.SaveChangesAsync();
            PublishOrder(order);
        }

        private async Task HandleAtPartner(string partner, MessageEnvelope message)
        {
            await using var context = _stores.Partner(partner);
            var order = MessageJson.Deserialize<OrderChanged>(message.Payload);
            var isReleased = message.Type is EventTypes.OrderClosed or EventTypes.OrderCompleted;

            if (order.ChannelReservationId is Guid id && await context.Reservations.FindAsync(id) is Reservation reservation)
            {
                // The last message to arrive wins.
                reservation.Status = isReleased ? ReservationStatus.Cancelled : ReservationStatus.Confirmed;
                reservation.OrderId = order.OrderId;
            }
            else
            {
                var block = await context.Blocks.FindAsync(order.OrderId);
                if (block is null) context.Blocks.Add(block = new RoomBlock { OrderId = order.OrderId, HotelId = order.HotelId, RoomNumber = order.RoomNumber, CheckIn = Days.Of(order.CheckIn), CheckOut = Days.Of(order.CheckOut) });
                block.IsReleased = isReleased;
            }

            await context.SaveChangesAsync();
        }

        public async Task SettleAsync()
        {
            while (!_network.IsIdle) await Task.Delay(20);
        }

        private static IQueryable<ChannelRoom> FreeRooms(ChannelDbContext context, Stay stay) =>
            new ReservationService(context, TimeProvider.System, Options.Create(new PartnerSettings())).FreeRooms(stay.CheckIn, stay.CheckOut);

        internal static Order NewOrder(int hotelId, Stay stay, Guid? reservationId) => new()
        {
            HotelId = hotelId, RoomNumber = stay.Room, FirstName = "-", LastName = "-", Status = OrderStatus.Awaiting, OverallPrice = 100,
            CheckIn = Days.Start(stay.CheckIn), CheckOut = Days.Start(stay.CheckOut), CreatedAt = DateTimeOffset.UtcNow, ChannelReservationId = reservationId
        };

        internal static async Task<Order?> PickSiteOrder(ApplicationDbContext context, Chance chance)
        {
            var query = context.Orders.Where(o => o.Status == OrderStatus.Awaiting && o.ChannelReservationId == null);
            var count = await query.CountAsync();
            return count == 0 ? null : await query.OrderBy(o => o.Id).Skip(chance.Next(count)).FirstOrDefaultAsync();
        }

        internal static async Task<Reservation?> PickReservation(ChannelDbContext context, Chance chance)
        {
            var query = context.Reservations.Where(r => r.Status == ReservationStatus.Confirmed);
            var count = await query.CountAsync();
            return count == 0 ? null : await query.OrderBy(r => r.CreatedAt).Skip(chance.Next(count)).FirstOrDefaultAsync();
        }
    }

    /// <summary>The implementation of this project: its real repositories, handlers, outbox, inbox and monitor.</summary>
    public sealed class ProtectedSystem : IBookingSystem
    {
        // The application polls once a second; here the interval only makes the experiment faster.
        private const int OutboxPollMs = 20;

        private sealed class Publisher(Network network, Chance chance, double faultProbability, string[] receivers) : IMessagePublisher
        {
            public Task PublishAsync(MessageEnvelope message, CancellationToken token = default)
            {
                foreach (var receiver in receivers) network.Send(receiver, message);

                // The process dies after sending, but before marking the event as sent: it will be sent again.
                return chance.Happens(faultProbability) ? throw new IOException("Process crashed.") : Task.CompletedTask;
            }
        }

        private readonly Stores _stores;
        private readonly Network _network;
        private readonly Chance _chance;
        private readonly TimeProvider _time;
        private readonly double _faultProbability;

        public ProtectedSystem(Stores stores, Network network, Chance chance, double faultProbability, TimeProvider time)
        {
            (_stores, _network, _chance, _faultProbability, _time) = (stores, network, chance, faultProbability, time);
            network.Connect("main", HandleOnSite);
            foreach (var partner in Stores.Partners) network.Connect(partner, m => HandleAtPartner(partner, m));
        }

        // An event is committed with the data, so there is no moment when it could be lost.
        public int LostMessages => 0;

        private ReservationService Service(ChannelDbContext context, string partner) =>
            new(context, _time, Options.Create(new PartnerSettings { Name = partner }));

        private static UnitOfWork UnitOfWork(ApplicationDbContext context) => new(null!, context);

        public ConsistencyAuditor Auditor(ApplicationDbContext context) =>
            new(context, null!, new DiscrepancyRepair(context), _time, NullLogger<ConsistencyAuditor>.Instance);

        public async Task SellOnSiteAsync(Stay stay)
        {
            await using var context = _stores.Main();
            var unitOfWork = UnitOfWork(context);
            var order = NaiveSystem.NewOrder(_stores.HotelId, stay, null);

            await unitOfWork.BeginTransactionAsync();
            try
            {
                if (!(await unitOfWork.Orders.Add(order)).IsSuccess) { await unitOfWork.RollbackAsync(); return; }
                await unitOfWork.SaveChangesAsync();
                unitOfWork.Outbox.Add(OrderEvent.From(order, order.Status, OrderChangeReason.PaymentSucceeded));
                await unitOfWork.SaveChangesAsync();
                await unitOfWork.CommitAsync();
            }
            catch (ConcurrencyConflictException) { await unitOfWork.RollbackAsync(); }
        }

        public async Task SellAtPartnerAsync(string partner, Stay stay)
        {
            await using var context = _stores.Partner(partner);
            await Service(context, partner).CreateAsync(new CreateReservation(_stores.HotelId, stay.Room, stay.CheckIn, stay.CheckOut, "Guest"));
        }

        public async Task CancelOnSiteAsync()
        {
            await using var context = _stores.Main();
            var order = await NaiveSystem.PickSiteOrder(context, _chance);
            if (order is not null)
                await new OrderTransitionService(UnitOfWork(context)).TryTransitionAsync(order.Id, OrderStatus.Awaiting, OrderStatus.Closed, OrderChangeReason.Manual);
        }

        public async Task CancelAtPartnerAsync(string partner)
        {
            await using var context = _stores.Partner(partner);
            var reservation = await NaiveSystem.PickReservation(context, _chance);
            if (reservation is not null) await Service(context, partner).CancelAsync(reservation.Id);
        }

        private async Task HandleOnSite(MessageEnvelope message)
        {
            await using var context = _stores.Main();
            var handler = new ChannelRequestHandler(UnitOfWork(context), new InventoryReader(context), Auditor(context), _time, NullLogger<ChannelRequestHandler>.Instance);
            await new InboxProcessor<ApplicationDbContext>(context).ProcessAsync("main", message, handler);
        }

        private async Task HandleAtPartner(string partner, MessageEnvelope message)
        {
            await using var context = _stores.Partner(partner);
            var handler = new InboundHandler(context, _time, Options.Create(new PartnerSettings { Name = partner }));
            await new InboxProcessor<ChannelDbContext>(context).ProcessAsync(partner, message, handler);
        }

        /// <summary>Sends pending events until cancelled, as the background service of the application does.</summary>
        public async Task RunOutboxAsync(CancellationToken token)
        {
            while (!token.IsCancellationRequested)
            {
                await DrainAsync();
                await Task.Delay(OutboxPollMs, CancellationToken.None);
            }
        }

        private async Task<int> DrainAsync()
        {
            var sent = 0;

            async Task Drain<TContext>(TContext context, string[] receivers) where TContext : DbContext
            {
                await using (context)
                {
                    var processor = new OutboxProcessor<TContext>(context, new Publisher(_network, _chance, _faultProbability, receivers));
                    try { sent += await processor.PublishBatchAsync(); }
                    catch (IOException) { sent++; }
                }
            }

            await Drain(_stores.Main(), Stores.Partners);
            foreach (var partner in Stores.Partners) await Drain(_stores.Partner(partner), ["main"]);
            return sent;
        }

        public async Task SettleAsync()
        {
            // Processing a message may create new ones.
            for (var quietRounds = 0; quietRounds < 3;)
            {
                var sent = await DrainAsync();
                quietRounds = sent == 0 && _network.IsIdle ? quietRounds + 1 : 0;
                await Task.Delay(10);
            }
        }
    }
}
