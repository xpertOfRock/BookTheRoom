using Application.Interfaces;
using Application.Messaging;
using Core.Entities;
using Core.Enums;
using Core.ValueObjects;
using Infrastructure;
using Infrastructure.Data.Repositories;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using RabbitMQ.Client;
using Shared.Messaging;
using Shared.Messaging.RabbitMq;
using Testcontainers.RabbitMq;

namespace Tests.IntegrationTests
{
    /// <summary>The whole path: outbox row -> RabbitMQ -> consumer -> inbox -> e-mail (SMTP is faked).</summary>
    [Collection("Database")]
    public class RabbitMqIntegrationTests(DatabaseFixture fixture) : IClassFixture<DatabaseFixture>, IAsyncLifetime
    {
        private readonly RabbitMqContainer _broker = new RabbitMqBuilder()
            .WithImage("rabbitmq:4.1-management").WithUsername("test").WithPassword("test").Build();

        private readonly Mock<IEmailService> _email = new();
        private RabbitMqSettings _settings = new();
        private ServiceProvider _services = null!;
        private RabbitMqConsumer<ApplicationDbContext, OrderNotificationHandler> _consumer = null!;

        public async Task InitializeAsync()
        {
            await _broker.StartAsync();

            _settings = new RabbitMqSettings
            {
                Host = _broker.Hostname,
                Port = _broker.GetMappedPublicPort(5672),
                UserName = "test",
                Password = "test",
                RetryDelayMilliseconds = 200,
                MaxDeliveries = 3,
                Partners = ["partner1", "partner2"]
            };

            var unitOfWork = new Mock<IUnitOfWork>();
            unitOfWork.Setup(u => u.Orders.GetById(It.IsAny<int>(), It.IsAny<CancellationToken>()))
                .ReturnsAsync((int id, CancellationToken _) => new Order { Id = id, HotelId = 1, RoomNumber = 101, Email = $"guest{id}@example.com" });
            unitOfWork.Setup(u => u.Hotels.GetById(It.IsAny<int>(), It.IsAny<CancellationToken>()))
                .ReturnsAsync(new Hotel { Id = 1, Name = "Grand Hotel", Address = new Address("Ukraine", "Lviv", "Lviv", "Main 1", "79000") });

            _services = new ServiceCollection()
                .AddScoped(_ => fixture.CreateContext())
                .AddScoped<InboxProcessor<ApplicationDbContext>>()
                .AddScoped(_ => new OrderNotificationHandler(unitOfWork.Object, _email.Object))
                .BuildServiceProvider();

            _consumer = new RabbitMqConsumer<ApplicationDbContext, OrderNotificationHandler>(
                RabbitMqTopology.Notifications,
                _services.GetRequiredService<IServiceScopeFactory>(), Options.Create(_settings),
                NullLogger<RabbitMqConsumer<ApplicationDbContext, OrderNotificationHandler>>.Instance);

            await _consumer.StartAsync(CancellationToken.None);
        }

        public async Task DisposeAsync()
        {
            await _consumer.StopAsync(CancellationToken.None);
            await _services.DisposeAsync();
            await _broker.DisposeAsync();
        }

        private static MessageEnvelope Confirmed(int orderId) => new(
            Guid.NewGuid(), orderId, EventTypes.OrderConfirmed, DateTimeOffset.UtcNow,
            MessageJson.Serialize(new OrderEvent(orderId, 1, 101, DateTimeOffset.UtcNow, DateTimeOffset.UtcNow,
                OrderStatus.Awaiting, OrderChangeReason.PaymentSucceeded)));

        private int EmailsTo(int orderId) =>
            _email.Invocations.ToArray().Count(i => (string)i.Arguments[0] == $"guest{orderId}@example.com");

        private static async Task WaitUntil(Func<Task<bool>> condition)
        {
            for (var i = 0; i < 150; i++)
            {
                if (await condition()) return;
                await Task.Delay(100);
            }
            Assert.Fail("The condition was not met in 15 seconds.");
        }

        private async Task<uint> CountDeadLetters()
        {
            await using var connection = await RabbitMqTopology.CreateFactory(_settings).CreateConnectionAsync();
            await using var channel = await connection.CreateChannelAsync();
            await RabbitMqTopology.DeclareAsync(channel, _settings, CancellationToken.None);
            return await channel.MessageCountAsync(RabbitMqTopology.Notifications.DeadName);
        }

        [Fact]
        public async Task OutboxEvent_ReachesTheConsumer()
        {
            await using (var context = fixture.CreateContext())
            {
                new OutboxRepository(context).Add(new OrderEvent(1, 1, 101, DateTimeOffset.UtcNow, DateTimeOffset.UtcNow,
                    OrderStatus.Awaiting, OrderChangeReason.PaymentSucceeded));
                await context.SaveChangesAsync();
            }

            await using var publisher = new RabbitMqPublisher(Options.Create(_settings));
            await using (var context = fixture.CreateContext())
                await new OutboxProcessor<ApplicationDbContext>(context, publisher).PublishBatchAsync();

            await WaitUntil(() => Task.FromResult(EmailsTo(1) == 1));
        }

        [Fact]
        public async Task EveryPartner_GetsItsOwnCopy_EvenIfItIsSwitchedOff()
        {
            await using var publisher = new RabbitMqPublisher(Options.Create(_settings));
            await publisher.PublishAsync(Confirmed(6));

            await using var connection = await RabbitMqTopology.CreateFactory(_settings).CreateConnectionAsync();
            await using var channel = await connection.CreateChannelAsync();

            foreach (var partner in _settings.Partners)
                await WaitUntil(async () => await channel.MessageCountAsync(RabbitMqTopology.Partner(partner).Name) == 1);
        }

        [Fact]
        public async Task DuplicateDelivery_SendsOneEmail()
        {
            await using var publisher = new RabbitMqPublisher(Options.Create(_settings));
            var message = Confirmed(2);

            await publisher.PublishAsync(message);
            await publisher.PublishAsync(message);
            await publisher.PublishAsync(Confirmed(3)); // Marks the moment when both copies have been taken from the queue.

            await WaitUntil(() => Task.FromResult(EmailsTo(3) == 1));
            await Task.Delay(300);
            Assert.Equal(1, EmailsTo(2));
        }

        [Fact]
        public async Task TemporaryFailure_IsRetried()
        {
            var attempts = 0;
            _email.Setup(e => e.SendEmail("guest4@example.com", It.IsAny<string>(), It.IsAny<string>()))
                  .Callback(() => { if (++attempts == 1) throw new Exception("SMTP down"); });

            await using var publisher = new RabbitMqPublisher(Options.Create(_settings));
            await publisher.PublishAsync(Confirmed(4));

            await WaitUntil(() => Task.FromResult(attempts == 2));
            await Task.Delay(600);
            Assert.Equal(2, attempts);
            Assert.Equal(0u, await CountDeadLetters());
        }

        [Fact]
        public async Task PermanentFailure_GoesToDeadLetterQueueAfterMaxDeliveries()
        {
            _email.Setup(e => e.SendEmail("guest5@example.com", It.IsAny<string>(), It.IsAny<string>())).Throws(new Exception("bad address"));

            await using var publisher = new RabbitMqPublisher(Options.Create(_settings));
            await publisher.PublishAsync(Confirmed(5));

            await WaitUntil(async () => await CountDeadLetters() == 1);
            Assert.Equal(_settings.MaxDeliveries, EmailsTo(5));
        }
    }
}
