using Application.Interfaces;
using Application.Messaging;
using Core.Entities;
using Core.Enums;
using Core.ValueObjects;
using Shared.Messaging;

namespace Tests.ApplicationTests.Messaging
{
    public class OrderNotificationHandlerTests
    {
        private readonly Mock<IUnitOfWork> _unitOfWork = new();
        private readonly Mock<IOrderRepository> _orders = new();
        private readonly Mock<IHotelRepository> _hotels = new();
        private readonly Mock<IEmailService> _email = new();
        private readonly Order _order = new() { Id = 5, HotelId = 7, RoomNumber = 101, Email = "guest@example.com" };

        public OrderNotificationHandlerTests()
        {
            _unitOfWork.Setup(u => u.Orders).Returns(_orders.Object);
            _unitOfWork.Setup(u => u.Hotels).Returns(_hotels.Object);
            _orders.Setup(o => o.GetById(5, It.IsAny<CancellationToken>())).ReturnsAsync(_order);
            _hotels.Setup(h => h.GetById(7, It.IsAny<CancellationToken>()))
                   .ReturnsAsync(new Hotel { Id = 7, Name = "Grand Hotel", Address = new Address("Ukraine", "Lviv", "Lviv", "Main 1", "79000") });
        }

        private Task Handle(OrderStatus status, OrderChangeReason reason) =>
            new OrderNotificationHandler(_unitOfWork.Object, _email.Object).HandleAsync(
                new MessageEnvelope(Guid.NewGuid(), 1, OrderEventTypes.For(status), DateTimeOffset.UtcNow,
                    MessageJson.Serialize(OrderEvent.From(_order, status, reason))));

        [Theory]
        [InlineData(OrderChangeReason.PaymentSucceeded)]
        [InlineData(OrderChangeReason.PaymentReconciled)]
        public async Task PaidOrder_SendsConfirmation(OrderChangeReason reason)
        {
            await Handle(OrderStatus.Awaiting, reason);

            _email.Verify(e => e.SendEmail("guest@example.com",
                It.Is<string>(s => s.Contains("confirmed")), It.Is<string>(b => b.Contains("Grand Hotel"))), Times.Once);
        }

        [Fact]
        public async Task PaymentNotReceived_TellsGuestThatCardWasNotCharged()
        {
            await Handle(OrderStatus.Closed, OrderChangeReason.PaymentNotReceived);

            _email.Verify(e => e.SendEmail("guest@example.com",
                It.Is<string>(s => s.Contains("not completed")), It.Is<string>(b => b.Contains("not charged"))), Times.Once);
        }

        [Theory]
        [InlineData(OrderStatus.Closed, OrderChangeReason.PaymentDeclined)]
        [InlineData(OrderStatus.Closed, OrderChangeReason.Manual)]
        public async Task OtherChanges_SendNothing(OrderStatus status, OrderChangeReason reason)
        {
            await Handle(status, reason);

            _email.VerifyNoOtherCalls();
        }

        [Fact]
        public async Task OrderWithoutEmail_SendsNothing()
        {
            _order.Email = null;

            await Handle(OrderStatus.Awaiting, OrderChangeReason.PaymentSucceeded);

            _email.VerifyNoOtherCalls();
        }

        [Fact]
        public async Task SmtpFailure_IsNotSwallowed_SoTheMessageIsRetried()
        {
            _email.Setup(e => e.SendEmail(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>())).Throws(new Exception("SMTP down"));

            await Assert.ThrowsAsync<Exception>(() => Handle(OrderStatus.Awaiting, OrderChangeReason.PaymentSucceeded));
        }

        [Fact]
        public void Event_ContainsNoPersonalData()
        {
            _order.FirstName = "Taras";
            _order.Phone = "+380000000000";

            var json = MessageJson.Serialize(OrderEvent.From(_order, OrderStatus.Awaiting, OrderChangeReason.PaymentSucceeded));

            Assert.DoesNotContain("guest@example.com", json);
            Assert.DoesNotContain("Taras", json);
            Assert.DoesNotContain("380000000000", json);
        }
    }
}
