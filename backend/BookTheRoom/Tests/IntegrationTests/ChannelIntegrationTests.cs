using Application.Ai;
using Application.Consistency;
using Application.Interfaces;
using Application.Messaging;
using Core.Entities;
using Core.Enums;
using Core.ValueObjects;
using Infrastructure;
using Infrastructure.Consistency;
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
    /// BookTheRoom and two partners with three real databases. The broker is replaced by explicit delivery,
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

        private sealed class TestTime : TimeProvider
        {
            private TimeSpan _offset;
            public void Advance(TimeSpan value) => _offset += value;
            public override DateTimeOffset GetUtcNow() => base.GetUtcNow() + _offset;
        }

        private readonly TestTime _time = new();
        private readonly Mock<IPaymentService> _payments = new();
        private readonly Mock<IAiClient> _ai = new();
        private const int Room = 101;
        private static readonly DateOnly CheckIn = new(2035, 5, 10);
        private static readonly DateOnly CheckOut = new(2035, 5, 13);
        private int _hotelId;

        public async Task InitializeAsync()
        {
            foreach (var partner in new[] { "partner1", "partner2" })
            {
                await using var channel = CreateChannel(partner);
                await channel.Database.EnsureDeletedAsync();
                await channel.Database.MigrateAsync();
            }

            await using var main = fixture.CreateContext();
            await main.OutboxMessages.ExecuteDeleteAsync();
            await main.Discrepancies.ExecuteDeleteAsync();
            await main.PartnerStatuses.ExecuteDeleteAsync();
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

        private ReservationService CreateService(ChannelDbContext context, string partner = "partner1") =>
            new(context, _time, Options.Create(new PartnerSettings { Name = partner }));

        private ChannelDbContext CreateChannel(string partner = "partner1")
        {
            var connection = new NpgsqlConnectionStringBuilder(fixture.ConnectionString) { Database = partner + "_test" };
            return new ChannelDbContext(new DbContextOptionsBuilder<ChannelDbContext>().UseNpgsql(connection.ConnectionString).Options);
        }

        private ChannelRequestHandler CreateRequestHandler(ApplicationDbContext context) =>
            new(new UnitOfWork(null!, context), new InventoryReader(context), CreateAuditor(context),
                _time, NullLogger<ChannelRequestHandler>.Instance);

        private async Task<List<MessageEnvelope>> TakeFromMain()
        {
            await using var context = fixture.CreateContext();
            var collector = new Collector();
            await new OutboxProcessor<ApplicationDbContext>(context, collector).PublishBatchAsync();
            return collector.Messages;
        }

        private async Task<List<MessageEnvelope>> TakeFromChannel(string partner = "partner1")
        {
            await using var context = CreateChannel(partner);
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

        private Task DeliverToChannel(params MessageEnvelope[] messages) => DeliverToPartner("partner1", messages);

        private async Task DeliverToPartner(string partner, IEnumerable<MessageEnvelope> messages)
        {
            foreach (var message in messages)
            {
                await using var context = CreateChannel(partner);
                await new InboxProcessor<ChannelDbContext>(context).ProcessAsync("channel", message, new InboundHandler(context, _time,
                    Options.Create(new PartnerSettings { Name = partner })));
            }
        }

        /// <summary>Delivers everything that both services have sent.</summary>
        private async Task Exchange()
        {
            await DeliverToMain((await TakeFromChannel()).Concat(await TakeFromChannel("partner2")).ToArray());
            var events = await TakeFromMain();
            await DeliverToPartner("partner1", events);
            await DeliverToPartner("partner2", events);
        }

        private async Task Sync()
        {
            await using (var context = CreateChannel())
                await CreateService(context).RequestSyncAsync();
            await Exchange();
        }

        private async Task<Result> Sell(string partner = "partner1")
        {
            await using var context = CreateChannel(partner);
            return await CreateService(context, partner)
                .CreateAsync(new CreateReservation(_hotelId, Room, CheckIn, CheckOut, "Olena"));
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
            return await CreateService(context).FreeRooms(CheckIn, CheckOut).AnyAsync();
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
        public async Task HeavyCompetitionForOneRoom_LosersGetAConflict_NotAnError()
        {
            // Found by the experiment: PostgreSQL resolves some of these races as a deadlock (40P01), not as a constraint violation.
            await Sync();
            var won = 0;

            for (var round = 0; round < 15; round++)
            {
                await using (var context = fixture.CreateContext()) await context.Orders.ExecuteDeleteAsync();
                await using (var context = CreateChannel()) await context.Reservations.ExecuteDeleteAsync();

                await Task.WhenAll(Enumerable.Range(0, 16).Select(async _ =>
                {
                    try { await BookOnSite(); Interlocked.Increment(ref won); }
                    catch (Application.Exceptions.ConcurrencyConflictException) { }
                }));
                Assert.Single(await GetHoldingOrders());

                var sales = await Task.WhenAll(Enumerable.Range(0, 16).Select(_ => Sell()));
                Assert.Equal(1, sales.Count(s => s.Outcome == Outcome.Ok));
            }

            Assert.Equal(15, won);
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

        [Fact]
        public async Task SiteAndTwoPartners_SellOneRoom_ExactlyOneWins_AndEveryoneAgrees()
        {
            await Sync();

            var site = Enumerable.Range(0, 5).Select(async _ =>
            {
                try { await BookOnSite(); } catch (Application.Exceptions.ConcurrencyConflictException) { }
            });
            await Task.WhenAll(site.Append(Sell("partner1")).Append(Sell("partner2")));
            await Exchange();

            var order = Assert.Single(await GetHoldingOrders());

            foreach (var partner in new[] { "partner1", "partner2" })
            {
                await using var context = CreateChannel(partner);
                var confirmed = await context.Reservations.CountAsync(r => r.Status == ReservationStatus.Confirmed);
                Assert.Equal(order.PartnerName == partner ? 1 : 0, confirmed);
                Assert.False(await context.Reservations.AnyAsync(r => r.Status == ReservationStatus.Pending));
                Assert.False(await CreateService(context, partner).FreeRooms(CheckIn, CheckOut).AnyAsync());
            }
        }

        [Fact]
        public async Task BothPartnersSell_FirstRequestWins_OtherIsRejected()
        {
            await Sync();
            var first = (await Sell("partner1")).Reservation!;
            var second = (await Sell("partner2")).Reservation!;

            await DeliverToMain((await TakeFromChannel("partner2")).ToArray());
            await Exchange();

            Assert.Equal("partner2", Assert.Single(await GetHoldingOrders()).PartnerName);
            Assert.Equal(ReservationStatus.Rejected, (await GetReservation(first.Id)).Status);
            await using var context = CreateChannel("partner2");
            Assert.Equal(ReservationStatus.Confirmed, (await context.Reservations.SingleAsync(r => r.Id == second.Id)).Status);
        }

        [Fact]
        public async Task PartnerCantCancelReservationOfAnotherPartner()
        {
            await Sync();
            var id = (await Sell("partner1")).Reservation!.Id;
            await Exchange();

            await using (var context = CreateChannel("partner2"))
            {
                context.AddToOutbox(EventTypes.ChannelReservationCancelled, new ReservationCancelled("partner2", id));
                await context.SaveChangesAsync();
            }

            var forged = (await TakeFromChannel("partner2")).ToArray();
            await Assert.ThrowsAsync<InvalidOperationException>(() => DeliverToMain(forged));
            Assert.Single(await GetHoldingOrders());
        }

        // ---- Cancellation ----

        [Fact]
        public async Task CancellationInChannel_ReleasesTheRoomEverywhere()
        {
            await Sync();
            var id = (await Sell()).Reservation!.Id;
            await Exchange();

            await using (var context = CreateChannel())
                Assert.Equal(Outcome.Ok, (await CreateService(context).CancelAsync(id)).Outcome);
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
            Assert.Equal(Outcome.Conflict, (await CreateService(context).CancelAsync(id)).Outcome);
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
            await using (var context = CreateChannel()) await CreateService(context).RequestSyncAsync();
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
            Assert.True(await CreateService(context).FreeRooms(CheckOut, CheckOut.AddDays(1)).AnyAsync());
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
            await using (var context = CreateChannel()) await CreateService(context).RequestSyncAsync();
            await DeliverToMain((await TakeFromChannel()).ToArray());
            var old = await TakeFromMain();
            await using (var context = fixture.CreateContext()) await context.Rooms.ExecuteDeleteAsync();
            await Sync();

            await DeliverToChannel(old.ToArray());

            Assert.False(await IsFreeInChannel());
        }

        // ---- Consistency monitor ----

        private ConsistencyAuditor CreateAuditor(ApplicationDbContext context) =>
            new(context, _payments.Object, new DiscrepancyRepair(context), _time, NullLogger<ConsistencyAuditor>.Instance);

        private ConsistencyService CreateConsistency(ApplicationDbContext context) => new(
            context, new DiscrepancyRepair(context), new OrderTransitionService(new UnitOfWork(null!, context)), _payments.Object,
            Options.Create(new RabbitMqSettings { Partners = ["partner1", "partner2"] }),
            new DiscrepancyAnalyst(_ai.Object), new EvidenceCollector(context, new QueueInspector(Options.Create(new RabbitMqSettings { Port = 1 })), _time, NullLogger<EvidenceCollector>.Instance),
            Mock.Of<IAiUsageStore>(), Options.Create(new Application.Settings.ClaudeSettings()), _time);

        /// <summary>One round of the monitor, a minute after the previous one, including the repairs it makes.</summary>
        private async Task Audit()
        {
            _time.Advance(TimeSpan.FromMinutes(1));
            await using (var context = fixture.CreateContext()) await CreateAuditor(context).RequestAuditAsync();

            var requests = await TakeFromMain();
            await DeliverToPartner("partner1", requests);
            await DeliverToPartner("partner2", requests);
            await Exchange(); // Reports to the site, repairs to the partners.
            await Exchange(); // Answers to the repairs.
        }

        private async Task AuditPayments()
        {
            _time.Advance(TimeSpan.FromMinutes(1));
            await using var context = fixture.CreateContext();
            await CreateAuditor(context).AuditPaymentsAsync();
        }

        private async Task<List<Discrepancy>> GetDiscrepancies()
        {
            await using var context = fixture.CreateContext();
            return await context.Discrepancies.OrderBy(d => d.Id).ToListAsync();
        }

        private async Task<string?> Apply(Discrepancy discrepancy, DiscrepancyAction action)
        {
            await using var context = fixture.CreateContext();
            return await CreateConsistency(context).ApplyAsync(discrepancy.Id, action, "xpert");
        }

        private async Task<Guid> SellAndConfirm()
        {
            await Sync();
            var id = (await Sell()).Reservation!.Id;
            await Exchange();
            return id;
        }

        private FaultInjector CreateFaults(ApplicationDbContext context) =>
            new(context, new OrderTransitionService(new UnitOfWork(null!, context)), _time);

        private async Task Break(Func<FaultInjector, Task<bool>> fault)
        {
            await using var context = fixture.CreateContext();
            Assert.True(await fault(CreateFaults(context)));
        }

        [Fact]
        public async Task Monitor_ConsistentSystem_FindsNothing()
        {
            await SellAndConfirm();

            for (var i = 0; i < 3; i++) await Audit();

            Assert.Empty(await GetDiscrepancies());
            await using var context = fixture.CreateContext();
            var overview = await CreateConsistency(context).GetOverviewAsync();
            Assert.All(overview.Partners, p => Assert.False(p.IsSilent));
        }

        [Fact]
        public async Task Monitor_EventOnItsWay_IsNotReported()
        {
            await Sync();
            await BookOnSite();
            var late = await TakeFromMain();

            await Audit();
            Assert.Equal(DiscrepancyStatus.Suspected, (await GetDiscrepancies())[0].Status);

            await DeliverToPartner("partner1", late);
            await DeliverToPartner("partner2", late);
            await Audit();

            Assert.Empty(await GetDiscrepancies());
        }

        [Fact]
        public async Task Monitor_SilentBooking_IsRepairedAutomatically()
        {
            await Sync();
            await Break(f => f.BookSilentlyAsync());

            for (var i = 0; i < 3; i++) await Audit();

            var found = await GetDiscrepancies();
            Assert.Equal(2, found.Count); // One for each partner.
            Assert.All(found, d =>
            {
                Assert.Equal(DiscrepancyType.MissingBlock, d.Type);
                Assert.Equal(DiscrepancyStatus.Resolved, d.Status);
                Assert.Equal(DiscrepancyAction.ResendOrderState, d.LastAction);
                Assert.Null(d.LastActionBy);
            });
        }

        [Fact]
        public async Task Monitor_SilentlyClosedOrder_ReleasesTheRoomEverywhere()
        {
            var id = await SellAndConfirm();
            var orderId = (await GetHoldingOrders()).Single().Id;
            await Break(f => f.CloseSilentlyAsync(orderId));

            for (var i = 0; i < 3; i++) await Audit();

            Assert.Equal(ReservationStatus.Cancelled, (await GetReservation(id)).Status);
            Assert.True(await IsFreeInChannel());
            var found = await GetDiscrepancies();
            Assert.Contains(found, d => d.Type == DiscrepancyType.ReservationOutdated && d.PartnerName == "partner1");
            Assert.Contains(found, d => d.Type == DiscrepancyType.StaleBlock && d.PartnerName == "partner2");
            Assert.All(found, d => Assert.Equal(DiscrepancyStatus.Resolved, d.Status));
        }

        private async Task<Discrepancy> LoseOrder()
        {
            var orderId = (await GetHoldingOrders()).Single().Id;
            await Break(f => f.LoseOrderAsync(orderId));
            for (var i = 0; i < 3; i++) await Audit();

            var lost = Assert.Single(await GetDiscrepancies(), d => d.Type == DiscrepancyType.ReservationWithoutOrder);
            Assert.Equal(DiscrepancyStatus.Open, lost.Status); // A human decides.
            Assert.Equal(0, lost.AutoAttempts);
            return lost;
        }

        [Fact]
        public async Task Monitor_LostOrder_IsRestoredByAdministrator()
        {
            var id = await SellAndConfirm();
            var lost = await LoseOrder();

            Assert.Null(await Apply(lost, DiscrepancyAction.AskPartnerToRepeat));
            for (var i = 0; i < 3; i++) await Audit();

            Assert.Equal(id, Assert.Single(await GetHoldingOrders()).ChannelReservationId);
            Assert.Equal(ReservationStatus.Confirmed, (await GetReservation(id)).Status);
            Assert.All(await GetDiscrepancies(), d => Assert.Equal(DiscrepancyStatus.Resolved, d.Status));
            Assert.Equal("xpert", (await GetDiscrepancies()).Single(d => d.Id == lost.Id).LastActionBy);
        }

        [Fact]
        public async Task Monitor_LostOrder_WhoseRoomIsTaken_EndsAsRejection_NotAsDoubleBooking()
        {
            var id = await SellAndConfirm();
            var lost = await LoseOrder();
            await BookOnSite();

            Assert.Null(await Apply(lost, DiscrepancyAction.AskPartnerToRepeat));
            for (var i = 0; i < 2; i++) await Audit();

            Assert.Null(Assert.Single(await GetHoldingOrders()).ChannelReservationId);
            Assert.Equal(ReservationStatus.Rejected, (await GetReservation(id)).Status);
        }

        [Fact]
        public async Task Monitor_LostOrder_CanBeCancelledAtThePartner()
        {
            var id = await SellAndConfirm();
            var lost = await LoseOrder();

            Assert.Null(await Apply(lost, DiscrepancyAction.RejectReservation));
            for (var i = 0; i < 2; i++) await Audit();

            Assert.Equal(ReservationStatus.Rejected, (await GetReservation(id)).Status);
            Assert.True(await IsFreeInChannel());
        }

        [Fact]
        public async Task Monitor_LostRequest_IsRepeatedAutomatically()
        {
            await Sync();
            var id = (await Sell()).Reservation!.Id;
            await TakeFromChannel(); // The broker has lost the request.

            for (var i = 0; i < 6; i++) await Audit();

            Assert.Equal(ReservationStatus.Confirmed, (await GetReservation(id)).Status);
            Assert.Single(await GetHoldingOrders());
            Assert.All(await GetDiscrepancies(), d => Assert.Equal(DiscrepancyStatus.Resolved, d.Status));
        }

        [Fact]
        public async Task Monitor_AfterRestoringTheSiteFromBackup_PartnersStillAcceptEvents()
        {
            await SellAndConfirm();
            // The event numbers start from the beginning, as after restoring an old backup.
            await using (var context = fixture.CreateContext())
            {
                await context.OutboxMessages.ExecuteDeleteAsync();
                await context.InboxMessages.ExecuteDeleteAsync();
                await context.Database.ExecuteSqlRawAsync("""ALTER SEQUENCE "OutboxMessages_Id_seq" RESTART WITH 1""");
            }

            await Audit();
            await CloseOnSite((await GetHoldingOrders()).Single().Id);
            await Exchange();

            Assert.True(await IsFreeInChannel());
        }

        [Fact]
        public async Task Analysis_GetsTheHistoryOfTheLostOrder_AndIsStoredWithTheDiscrepancy()
        {
            await SellAndConfirm();
            var lost = await LoseOrder();
            await BookOnSite();

            string? question = null;
            _ai.Setup(a => a.IsConfigured).Returns(true);
            _ai.Setup(a => a.AskAsync(It.IsAny<AiRequest>(), It.IsAny<CancellationToken>()))
               .Callback<AiRequest, CancellationToken>((r, _) => question = r.Messages[0].Text)
               .ReturnsAsync(new AiAnswer("""{"explanation":"e","cause":"OrderDeleted","consequences":"c","action":"RejectReservation","confidence":"High"}""", "fake", 0));

            await using (var context = fixture.CreateContext()) Assert.True(await CreateConsistency(context).AnalyseAsync(lost.Id));

            // Evidence from three places: stored events, orders and the reports of the partner.
            Assert.Contains("order.confirmed (status Awaiting, reason ChannelBooking)", question);
            Assert.Contains("made by the site", question);
            Assert.DoesNotContain("Olena", question);

            await using var check = fixture.CreateContext();
            var view = (await CreateConsistency(check).GetOverviewAsync()).Discrepancies.Single(d => d.Id == lost.Id);
            Assert.Equal(("OrderDeleted", "RejectReservation"), (view.Analysis!.Cause, view.Analysis.RecommendedAction));
            // Advice changes nothing by itself.
            Assert.Equal("Open", view.Status);
            Assert.Null(view.LastAction);
        }

        [Fact]
        public async Task Monitor_RefusesActionsThatDoNotFit()
        {
            await SellAndConfirm();
            var lost = await LoseOrder();

            Assert.NotNull(await Apply(lost, DiscrepancyAction.RefundPayment));
            Assert.Null(await Apply(lost, DiscrepancyAction.Ignore));
            Assert.NotNull(await Apply(lost, DiscrepancyAction.RejectReservation)); // Already dealt with.

            await Audit();
            Assert.Equal(DiscrepancyStatus.Ignored, (await GetDiscrepancies()).Single(d => d.Id == lost.Id).Status);
        }

        [Fact]
        public async Task Payments_ChargedButClosed_IsRefundedOnlyByAdministrator()
        {
            var orderId = await BookOnSite();
            await CloseOnSite(orderId);
            var isPaid = true;
            _payments.Setup(p => p.HasSuccessfulTransactionAsync(orderId.ToString(), It.IsAny<DateTimeOffset>())).ReturnsAsync(() => isPaid);
            _payments.Setup(p => p.RefundAsync(orderId.ToString(), It.IsAny<DateTimeOffset>())).ReturnsAsync(() => { isPaid = false; return true; });

            _time.Advance(TimeSpan.FromMinutes(30));
            await AuditPayments();
            await AuditPayments();

            var paid = Assert.Single(await GetDiscrepancies());
            Assert.Equal((DiscrepancyType.PaidButClosed, DiscrepancyStatus.Open), (paid.Type, paid.Status));
            _payments.Verify(p => p.RefundAsync(It.IsAny<string>(), It.IsAny<DateTimeOffset>()), Times.Never);

            Assert.Null(await Apply(paid, DiscrepancyAction.RefundPayment));
            await AuditPayments();

            Assert.Equal(DiscrepancyStatus.Resolved, Assert.Single(await GetDiscrepancies()).Status);
        }

        [Fact]
        public async Task Payments_ProviderIsDown_KnownProblemIsNotConsideredSolved()
        {
            var orderId = await BookOnSite();
            _payments.Setup(p => p.HasSuccessfulTransactionAsync(It.IsAny<string>(), It.IsAny<DateTimeOffset>())).ReturnsAsync(false);
            _time.Advance(TimeSpan.FromMinutes(30));
            await AuditPayments();
            await AuditPayments();

            _payments.Setup(p => p.HasSuccessfulTransactionAsync(It.IsAny<string>(), It.IsAny<DateTimeOffset>())).ThrowsAsync(new Exception("Braintree down"));
            await AuditPayments();
            var unpaid = Assert.Single(await GetDiscrepancies());
            Assert.Equal((DiscrepancyType.ConfirmedButUnpaid, DiscrepancyStatus.Open), (unpaid.Type, unpaid.Status));

            Assert.Null(await Apply(unpaid, DiscrepancyAction.CloseOrder));
            Assert.Empty(await GetHoldingOrders());
            Assert.Equal(orderId, unpaid.OrderId);
        }
    }
}
