using Application.Exceptions;
using Application.Interfaces;
using Application.Messaging;
using Core.Entities;
using Core.Enums;
using Infrastructure;
using Infrastructure.Data.Repositories;
using Microsoft.EntityFrameworkCore;
using Shared.Messaging;
using Shared.Messaging.RabbitMq;

namespace Tests.IntegrationTests
{
    /// <summary>Outbox, inbox and order transitions against a real PostgreSQL.</summary>
    [Collection("Database")]
    public class OutboxIntegrationTests(DatabaseFixture fixture) : IClassFixture<DatabaseFixture>, IAsyncLifetime
    {
        private sealed class FakePublisher : IMessagePublisher
        {
            public List<MessageEnvelope> Published { get; } = new();
            public int? FailAfter { get; set; }
            public Func<Task>? OnPublish { get; set; }

            public async Task PublishAsync(MessageEnvelope message, CancellationToken token = default)
            {
                if (Published.Count >= FailAfter) throw new InvalidOperationException("The broker is down.");
                if (OnPublish is not null) await OnPublish();
                lock (Published) Published.Add(message);
            }
        }

        private sealed class CountingHandler(Func<Task>? action = null) : IMessageHandler
        {
            private int _calls;
            public int Calls => _calls;

            public async Task HandleAsync(MessageEnvelope message, CancellationToken token = default)
            {
                Interlocked.Increment(ref _calls);
                if (action is not null) await action();
            }
        }

        // The database is shared by the tests of this class.
        public async Task InitializeAsync()
        {
            await using var context = fixture.CreateContext();
            await context.OutboxMessages.ExecuteDeleteAsync();
            await context.Orders.ExecuteDeleteAsync();
        }

        public Task DisposeAsync() => Task.CompletedTask;

        private static UnitOfWork CreateUnitOfWork(ApplicationDbContext context) => new(null!, context);

        private static OrderTransitionService CreateTransitions(ApplicationDbContext context) => new(CreateUnitOfWork(context));

        private async Task<int> SeedOrder(OrderStatus status = OrderStatus.PendingPayment, int room = 101)
        {
            await using var context = fixture.CreateContext();
            var checkIn = new DateTimeOffset(2030, 1, 10, 0, 0, 0, TimeSpan.Zero);
            var order = new Order
            {
                HotelId = 1, RoomNumber = room, FirstName = "A", LastName = "B", Status = status,
                CheckIn = checkIn, CheckOut = checkIn.AddDays(2), CreatedAt = DateTimeOffset.UtcNow
            };
            context.Orders.Add(order);
            await context.SaveChangesAsync();
            return order.Id;
        }

        private async Task SeedEvents(int count)
        {
            await using var context = fixture.CreateContext();
            var outbox = new OutboxRepository(context);
            for (var i = 1; i <= count; i++)
                outbox.Add(new OrderEvent(i, 1, 101, DateTimeOffset.UtcNow, DateTimeOffset.UtcNow, OrderStatus.Awaiting, OrderChangeReason.Manual));
            await context.SaveChangesAsync();
        }

        private async Task<int> Publish(IMessagePublisher publisher)
        {
            await using var context = fixture.CreateContext();
            return await new OutboxProcessor<ApplicationDbContext>(context, publisher).PublishBatchAsync();
        }

        private async Task<int> CountPending()
        {
            await using var context = fixture.CreateContext();
            return await context.OutboxMessages.CountAsync(m => m.ProcessedAt == null);
        }

        // ---- Transitions ----

        [Fact]
        public async Task Transition_StoresStatusAndEventTogether()
        {
            var id = await SeedOrder();

            await using (var context = fixture.CreateContext())
                Assert.True(await CreateTransitions(context).TryTransitionAsync(id, OrderStatus.PendingPayment, OrderStatus.Awaiting, OrderChangeReason.PaymentSucceeded));

            await using var check = fixture.CreateContext();
            Assert.Equal(OrderStatus.Awaiting, (await check.Orders.SingleAsync(o => o.Id == id)).Status);
            var message = await check.OutboxMessages.SingleAsync();
            Assert.Equal(EventTypes.OrderConfirmed, message.Type);
            Assert.Equal(id, MessageJson.Deserialize<OrderEvent>(message.Payload).OrderId);
        }

        [Fact]
        public async Task Transition_FromAnotherStatus_ChangesNothing()
        {
            var id = await SeedOrder(OrderStatus.Closed);

            await using (var context = fixture.CreateContext())
                Assert.False(await CreateTransitions(context).TryTransitionAsync(id, OrderStatus.PendingPayment, OrderStatus.Awaiting, OrderChangeReason.PaymentReconciled));

            await using var check = fixture.CreateContext();
            Assert.Equal(OrderStatus.Closed, (await check.Orders.SingleAsync(o => o.Id == id)).Status);
            Assert.Empty(await check.OutboxMessages.ToListAsync());
        }

        [Fact]
        public async Task ConcurrentTransitions_OnlyOneWins_AndOneEventExists()
        {
            var id = await SeedOrder();

            var results = await Task.WhenAll(Enumerable.Range(0, 10).Select(async i =>
            {
                await using var context = fixture.CreateContext();
                return await CreateTransitions(context).TryTransitionAsync(
                    id, OrderStatus.PendingPayment, i % 2 == 0 ? OrderStatus.Awaiting : OrderStatus.Closed, OrderChangeReason.PaymentReconciled);
            }));

            Assert.Equal(1, results.Count(won => won));
            Assert.Equal(1, await CountPending());
        }

        [Fact]
        public async Task ReopeningOrder_WhoseDatesAreTaken_IsConflict_AndLeavesNoEvent()
        {
            var closed = await SeedOrder(OrderStatus.Closed);
            await SeedOrder(OrderStatus.Awaiting);

            await using var context = fixture.CreateContext();
            await Assert.ThrowsAsync<ConcurrencyConflictException>(() =>
                CreateTransitions(context).TryTransitionAsync(closed, OrderStatus.Closed, OrderStatus.Awaiting, OrderChangeReason.Manual));

            Assert.Equal(0, await CountPending());
        }

        [Fact]
        public async Task Rollback_DoesNotLeakEventIntoNextSaveOnTheSameContext()
        {
            var id = await SeedOrder();
            await using var context = fixture.CreateContext();
            var unitOfWork = CreateUnitOfWork(context);

            await unitOfWork.BeginTransactionAsync();
            unitOfWork.Outbox.Add(new OrderEvent(id, 1, 101, default, default, OrderStatus.Closed, OrderChangeReason.Manual));
            await unitOfWork.RollbackAsync();
            await unitOfWork.SaveChangesAsync();

            Assert.Equal(0, await CountPending());
        }

        // ---- Outbox ----

        [Fact]
        public async Task Publish_SendsInOrder_AndOnlyOnce()
        {
            await SeedEvents(3);
            var publisher = new FakePublisher();

            Assert.Equal(3, await Publish(publisher));
            Assert.Equal(0, await Publish(publisher));

            Assert.Equal(publisher.Published.OrderBy(m => m.Sequence), publisher.Published);
            Assert.Equal(3, publisher.Published.Select(m => m.MessageId).Distinct().Count());
        }

        [Fact]
        public async Task BrokerFailureInTheMiddle_KeepsTheRest_AndNothingIsSentTwice()
        {
            await SeedEvents(5);
            var publisher = new FakePublisher { FailAfter = 2 };

            await Assert.ThrowsAsync<InvalidOperationException>(() => Publish(publisher));
            Assert.Equal(3, await CountPending());

            publisher.FailAfter = null;
            Assert.Equal(3, await Publish(publisher));
            Assert.Equal(5, publisher.Published.Select(m => m.MessageId).Distinct().Count());
            Assert.Equal(5, publisher.Published.Count);
        }

        [Fact]
        public async Task TwoInstances_DoNotPublishTheSameEvents()
        {
            await SeedEvents(OutboxProcessor<ApplicationDbContext>.BatchSize);
            var second = new FakePublisher();
            var started = false;

            // While the first instance holds its batch, the second one must see nothing to do.
            var first = new FakePublisher
            {
                OnPublish = async () =>
                {
                    if (started) return;
                    started = true;
                    Assert.Equal(0, await Publish(second));
                }
            };

            Assert.Equal(OutboxProcessor<ApplicationDbContext>.BatchSize, await Publish(first));
            Assert.Empty(second.Published);
        }

        // ---- Inbox ----

        private async Task<bool> Process(MessageEnvelope message, IMessageHandler handler, string consumer = "test")
        {
            await using var context = fixture.CreateContext();
            return await new InboxProcessor<ApplicationDbContext>(context).ProcessAsync(consumer, message, handler);
        }

        private static MessageEnvelope NewMessage() => new(Guid.NewGuid(), 1, EventTypes.OrderConfirmed, DateTimeOffset.UtcNow, "{}");

        [Fact]
        public async Task Inbox_ConcurrentDuplicates_AreHandledOnce()
        {
            var message = NewMessage();
            var handler = new CountingHandler(() => Task.Delay(100));

            var results = await Task.WhenAll(Enumerable.Range(0, 5).Select(_ => Process(message, handler)));

            Assert.Equal(1, results.Count(handled => handled));
            Assert.Equal(1, handler.Calls);
        }

        [Fact]
        public async Task Inbox_AfterFailure_TheMessageCanBeRetried()
        {
            var message = NewMessage();

            await Assert.ThrowsAsync<InvalidOperationException>(() =>
                Process(message, new CountingHandler(() => throw new InvalidOperationException("SMTP down"))));

            Assert.True(await Process(message, new CountingHandler()));
        }

        [Fact]
        public async Task Inbox_DifferentConsumers_EachHandleTheMessage()
        {
            var message = NewMessage();
            var handler = new CountingHandler();

            Assert.True(await Process(message, handler, "one"));
            Assert.True(await Process(message, handler, "two"));
        }
    }
}
