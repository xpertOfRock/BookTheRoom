using Application.Messaging;
using Core.Entities;
using Core.Enums;
using Core.ValueObjects;
using Infrastructure;
using Infrastructure.Data.Repositories;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Npgsql;
using PartnerChannel;
using Shared.Messaging;
using Shared.Messaging.RabbitMq;

namespace Tests.IntegrationTests
{
    /// <summary>
    /// BookTheRoom and the partner channel with two real databases. The broker is replaced by explicit delivery,
    /// so that the tests decide what arrives, when, how many times and in which order.
    /// </summary>
    [Collection("Database")]
    public class ChannelIntegrationTests(DatabaseFixture fixture) : IClassFixture<DatabaseFixture>, IAsyncLifetime
    {
        private sealed class Collector : IMessagePublisher
        {
            public List<MessageEnvelope> Messages { get; } = new();

            public Task PublishAsync(MessageEnvelope message, CancellationToken token = default)
            {
                Messages.Add(message);
                return Task.CompletedTask;
            }
        }

        private const int Room = 101;
        private static readonly DateOnly CheckIn = new(2035, 5, 10);
        private static readonly DateOnly CheckOut = new(2035, 5, 13);
        private int _hotelId;

        public async Task InitializeAsync()
        {
            await using (var channel = CreateChannel())
            {
                await channel.Database.EnsureDeletedAsync();
                await channel.Database.MigrateAsync();
            }

            await using var main = fixture.CreateContext();
            await main.OutboxMessages.ExecuteDeleteAsync();
            await main.Orders.ExecuteDeleteAsync();
            await main.Rooms.ExecuteDeleteAsync();

            var hotel = new Hotel
            {
                Name = "Grand Hotel", Description = "d", Rating = 4, Images = new List<string>(),
                Address = new Address("Ukraine", "Lviv", "Lviv", "Main 1", "79000")
            };
            main.Hotels.Add(hotel);
            await main.SaveChangesAsync();
            _hotelId = hotel.Id;

            main.Rooms.Add(new Room { HotelId = hotel.Id, Number = Room, Name = "Standard", Description = "d", Price = 100, Category = RoomCategory.OneBedApartments, Images = new List<string>() });
            await main.SaveChangesAsync();
        }

        public Task DisposeAsync() => Task.CompletedTask;

        // ---- Infrastructure of the tests ----

        private ChannelDbContext CreateChannel()
        {
            var connection = new NpgsqlConnectionStringBuilder(fixture.ConnectionString) { Database = "partner_channel_test" };
            return new ChannelDbContext(new DbContextOptionsBuilder<ChannelDbContext>().UseNpgsql(connection.ConnectionString).Options);
        }

        private static ChannelRequestHandler CreateRequestHandler(ApplicationDbContext context) =>
            new(new UnitOfWork(null!, context), new InventoryReader(context), TimeProvider.System, NullLogger<ChannelRequestHandler>.Instance);

        private async Task<List<MessageEnvelope>> TakeFromMain()
        {
            await using var context = fixture.CreateContext();
            var collector = new Collector();
            await new OutboxProcessor<ApplicationDbContext>(context, collector).PublishBatchAsync();
            return collector.Messages;
        }

        private async Task<List<MessageEnvelope>> TakeFromChannel()
        {
            await using var context = CreateChannel();
            var collector = new Collector();
            await new OutboxProcessor<ChannelDbContext>(context, collector).PublishBatchAsync();
            return collector.Messages;
        }

        private async Task DeliverToMain(params MessageEnvelope[] messages)
        {
            foreach (var message in messages)
            {
                await using var context = fixture.CreateContext();
                await new InboxProcessor<ApplicationDbContext>(context).ProcessAsync("main", message, CreateRequestHandler(context));
            }
        }

        private async Task DeliverToChannel(params MessageEnvelope[] messages)
        {
            foreach (var message in messages)
            {
                await using var context = CreateChannel();
                await new InboxProcessor<ChannelDbContext>(context).ProcessAsync("channel", message, new InboundHandler(context, TimeProvider.System));
            }
        }

        /// <summary>Delivers everything that both services have sent.</summary>
        private async Task Exchange()
        {
            await DeliverToMain((await TakeFromChannel()).ToArray());
            await DeliverToChannel((await TakeFromMain()).ToArray());
        }

        private async Task Sync()
        {
            await using (var context = CreateChannel())
                await new ReservationService(context, TimeProvider.System).RequestSyncAsync();
            await Exchange();
        }

        private async Task<Result> Sell(string guest = "Olena")
        {
            await using var context = CreateChannel();
            return await new ReservationService(context, TimeProvider.System)
                .CreateAsync(new CreateReservation(_hotelId, Room, CheckIn, CheckOut, guest));
        }

        private static DateTimeOffset Midnight(DateOnly day) => new(day.ToDateTime(TimeOnly.MinValue), TimeSpan.Zero);

        private Order SiteOrder() => new()
        {
            HotelId = _hotelId, RoomNumber = Room, FirstName = "A", LastName = "B", Status = OrderStatus.Awaiting,
            CheckIn = Midnight(CheckIn), CheckOut = Midnight(CheckOut), CreatedAt = DateTimeOffset.UtcNow
        };

        private async Task<int> BookOnSite()
        {
            await using var context = fixture.CreateContext();
            var unitOfWork = new UnitOfWork(null!, context);
            var order = SiteOrder();
            await unitOfWork.BeginTransactionAsync();
            context.Orders.Add(order);
            await unitOfWork.SaveChangesAsync();
            unitOfWork.Outbox.Add(OrderEvent.From(order, order.Status, OrderChangeReason.PaymentSucceeded));
            await unitOfWork.SaveChangesAsync();
            await unitOfWork.CommitAsync();
            return order.Id;
        }

        private async Task CloseOnSite(int orderId)
        {
            await using var context = fixture.CreateContext();
            Assert.True(await new OrderTransitionService(new UnitOfWork(null!, context))
                .TryTransitionAsync(orderId, OrderStatus.Awaiting, OrderStatus.Closed, OrderChangeReason.Manual));
        }

        private async Task<Reservation> GetReservation(Guid id)
        {
            await using var context = CreateChannel();
            return await context.Reservations.SingleAsync(r => r.Id == id);
        }

        private async Task<List<Order>> GetHoldingOrders()
        {
            await using var context = fixture.CreateContext();
            return await context.Orders.Where(o => OrderStatuses.HoldingRoom.Contains(o.Status)).ToListAsync();
        }

        private async Task<bool> IsFreeInChannel()
        {
            await using var context = CreateChannel();
            return await new ReservationService(context, TimeProvider.System).FreeRooms(CheckIn, CheckOut).AnyAsync();
        }

        // ---- Sales ----

        [Fact]
        public async Task Sale_IsPendingUntilMainSystemAcceptsIt()
        {
            await Sync();

            var sale = await Sell();
            Assert.Equal(ReservationStatus.Pending, sale.Reservation!.Status);
            Assert.False(await IsFreeInChannel());

            await Exchange();

            var reservation = await GetReservation(sale.Reservation.Id);
            var order = Assert.Single(await GetHoldingOrders());
            Assert.Equal(ReservationStatus.Confirmed, reservation.Status);
            Assert.Equal(order.Id, reservation.OrderId);
            Assert.Equal(reservation.Id, order.ChannelReservationId);
            Assert.Equal(300, order.OverallPrice);
            Assert.Equal(reservation.Price, order.OverallPrice);
        }

        [Fact]
        public async Task RoomSoldOnSite_BeforeChannelHeardAboutIt_SaleIsRejected()
        {
            await Sync();
            await BookOnSite(); // The event is not delivered yet: the channel still sees a free room.

            var sale = await Sell();
            Assert.Equal(Outcome.Ok, sale.Outcome);
            await Exchange();

            var reservation = await GetReservation(sale.Reservation!.Id);
            Assert.Equal(ReservationStatus.Rejected, reservation.Status);
            Assert.NotNull(reservation.RejectionReason);
            Assert.Null(Assert.Single(await GetHoldingOrders()).ChannelReservationId);
            Assert.False(await IsFreeInChannel());
        }

        [Fact]
        public async Task RoomSoldOnSite_WhileRequestIsBeingProcessed_SaleIsRejected()
        {
            await Sync();
            var sale = await Sell();
            var request = await TakeFromChannel();

            // The site's order is inserted but not committed: the handler's own check can't see it,
            // so only the exclusion constraint can stop the second booking.
            await using var context = fixture.CreateContext();
            await using var transaction = await context.Database.BeginTransactionAsync();
            context.Orders.Add(SiteOrder());
            await context.SaveChangesAsync();

            var processing = DeliverToMain(request.ToArray());
            await Task.Delay(500);
            Assert.False(processing.IsCompleted);

            await transaction.CommitAsync();
            await processing;
            await DeliverToChannel((await TakeFromMain()).ToArray());

            Assert.Equal(ReservationStatus.Rejected, (await GetReservation(sale.Reservation!.Id)).Status);
            Assert.Single(await GetHoldingOrders());
        }

        [Fact]
        public async Task ManyParallelSalesOfOneRoom_ExactlyOneSurvives()
        {
            await Sync();

            var site = Enumerable.Range(0, 10).Select(async _ =>
            {
                try { await BookOnSite(); } catch (Application.Exceptions.ConcurrencyConflictException) { }
            });
            var channel = Enumerable.Range(0, 10).Select(_ => Sell());

            await Task.WhenAll(site.Concat(channel));
            await Exchange();

            var order = Assert.Single(await GetHoldingOrders());

            await using var context = CreateChannel();
            var held = await context.Reservations.Where(r => Reservation.HoldingRoom.Contains(r.Status)).ToListAsync();
            Assert.Equal(order.ChannelReservationId is null ? 0 : 1, held.Count);
            Assert.DoesNotContain(await context.Reservations.ToListAsync(), r => r.Status == ReservationStatus.Pending);
        }

        [Fact]
        public async Task ParallelSalesInChannel_OnlyOneIsRecorded()
        {
            await Sync();

            var results = await Task.WhenAll(Enumerable.Range(0, 10).Select(_ => Sell()));

            Assert.Equal(1, results.Count(r => r.Outcome == Outcome.Ok));
            Assert.Single(await TakeFromChannel());
        }

        [Fact]
        public async Task RepeatedRequest_CreatesOneOrder()
        {
            await Sync();
            await Sell();
            var request = (await TakeFromChannel()).Single();

            await DeliverToMain(request, request, request with { MessageId = Guid.NewGuid() });

            Assert.Single(await GetHoldingOrders());
            Assert.Single(await TakeFromMain());
        }

        [Fact]
        public async Task RoomDeletedMeanwhile_SaleIsRejected()
        {
            await Sync();
            var sale = await Sell();
            await using (var context = fixture.CreateContext()) await context.Rooms.ExecuteDeleteAsync();

            await Exchange();

            Assert.Equal(ReservationStatus.Rejected, (await GetReservation(sale.Reservation!.Id)).Status);
        }

        // ---- Cancellation ----

        [Fact]
        public async Task CancellationInChannel_ReleasesTheRoomEverywhere()
        {
            await Sync();
            var id = (await Sell()).Reservation!.Id;
            await Exchange();

            await using (var context = CreateChannel())
                Assert.Equal(Outcome.Ok, (await new ReservationService(context, TimeProvider.System).CancelAsync(id)).Outcome);
            Assert.False(await IsFreeInChannel()); // Not released until the main system agrees.

            await Exchange();

            Assert.Equal(ReservationStatus.Cancelled, (await GetReservation(id)).Status);
            Assert.Empty(await GetHoldingOrders());
            Assert.True(await IsFreeInChannel());
        }

        [Fact]
        public async Task PendingReservation_CantBeCancelled()
        {
            await Sync();
            var id = (await Sell()).Reservation!.Id;

            await using var context = CreateChannel();
            Assert.Equal(Outcome.Conflict, (await new ReservationService(context, TimeProvider.System).CancelAsync(id)).Outcome);
        }

        [Fact]
        public async Task OrderClosedByHotel_CancelsTheReservation()
        {
            await Sync();
            var id = (await Sell()).Reservation!.Id;
            await Exchange();

            await CloseOnSite((await GetHoldingOrders()).Single().Id);
            await Exchange();

            Assert.Equal(ReservationStatus.Cancelled, (await GetReservation(id)).Status);
            Assert.True(await IsFreeInChannel());
        }

        // ---- Delivery problems ----

        [Fact]
        public async Task EventsInWrongOrder_DoNotOccupyAReleasedRoom()
        {
            await Sync();
            await CloseOnSite(await BookOnSite());
            var events = await TakeFromMain();
            Assert.Equal(2, events.Count);

            await DeliverToChannel(events[1], events[0]);

            Assert.True(await IsFreeInChannel());
        }

        [Fact]
        public async Task LateSnapshot_DoesNotOccupyAReleasedRoom()
        {
            var orderId = await BookOnSite();
            var booked = await TakeFromMain();
            await using (var context = CreateChannel()) await new ReservationService(context, TimeProvider.System).RequestSyncAsync();
            await DeliverToMain((await TakeFromChannel()).ToArray());
            var snapshot = await TakeFromMain();
            await CloseOnSite(orderId);
            var closed = await TakeFromMain();

            await DeliverToChannel(booked.Concat(closed).Concat(snapshot).ToArray());

            Assert.True(await IsFreeInChannel());
        }

        // ---- Inventory ----

        [Fact]
        public async Task Snapshot_BringsRoomsAndBookingsMadeBeforeTheChannelWasConnected()
        {
            await BookOnSite();
            await TakeFromMain(); // Published long ago, the channel didn't exist yet.

            await Sync();

            Assert.False(await IsFreeInChannel());
            await using var context = CreateChannel();
            Assert.True(await new ReservationService(context, TimeProvider.System).FreeRooms(CheckOut, CheckOut.AddDays(1)).AnyAsync());
        }

        [Fact]
        public async Task RoomRemovedFromInventory_IsNotSoldAnymore()
        {
            await Sync();
            await using (var context = fixture.CreateContext()) await context.Rooms.ExecuteDeleteAsync();

            await Sync();

            Assert.Equal(Outcome.Conflict, (await Sell()).Outcome);
        }

        [Fact]
        public async Task OlderSnapshot_IsIgnored()
        {
            await using (var context = CreateChannel()) await new ReservationService(context, TimeProvider.System).RequestSyncAsync();
            await DeliverToMain((await TakeFromChannel()).ToArray());
            var old = await TakeFromMain();
            await using (var context = fixture.CreateContext()) await context.Rooms.ExecuteDeleteAsync();
            await Sync();

            await DeliverToChannel(old.ToArray());

            Assert.False(await IsFreeInChannel());
        }
    }
}
