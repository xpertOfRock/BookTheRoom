using Application.Interfaces;
using Core.Contracts;
using Core.Entities;
using Core.Enums;
using Infrastructure.Data.BackgroundServices.Services;
using Microsoft.Extensions.Logging.Abstractions;

namespace Tests.InfrastructureTests
{
    // Reconciliation of orders stuck in PendingPayment (request died between reserving
    // the room and recording the payment result).
    public class OrderStatusUpdaterServiceTests
    {
        private readonly Mock<IUnitOfWork> _unitOfWork = new();
        private readonly Mock<IOrderRepository> _orders = new();
        private readonly Mock<IPaymentService> _payments = new();
        private readonly Mock<IEmailService> _email = new();
        private readonly Mock<IHotelRepository> _hotels = new();
        private readonly OrderStatusUpdaterService _service;

        public OrderStatusUpdaterServiceTests()
        {
            _unitOfWork.Setup(u => u.Orders).Returns(_orders.Object);
            _unitOfWork.Setup(u => u.Hotels).Returns(_hotels.Object);
            _hotels.Setup(h => h.GetById(It.IsAny<int>(), It.IsAny<CancellationToken>()))
                   .ReturnsAsync(new Hotel { Id = 7, Name = "Grand Hotel" });

            _orders.Setup(o => o.GetStalePendingPayments(It.IsAny<DateTimeOffset>(), It.IsAny<CancellationToken>()))
                   .ReturnsAsync(new List<Order>
                   {
                       new() { Id = 1, HotelId = 7, Email = "paid@example.com", Status = OrderStatus.PendingPayment },
                       new() { Id = 2, HotelId = 7, Email = "unpaid@example.com", Status = OrderStatus.PendingPayment }
                   });

            _service = new OrderStatusUpdaterService(
                _unitOfWork.Object, _payments.Object, _email.Object, NullLogger<OrderStatusUpdaterService>.Instance);
        }

        [Fact]
        public async Task GuestIsNotifiedAboutBothOutcomes()
        {
            _payments.Setup(p => p.HasSuccessfulTransactionAsync("1")).ReturnsAsync(true);
            _payments.Setup(p => p.HasSuccessfulTransactionAsync("2")).ReturnsAsync(false);

            await _service.UpdateOrderStatus();

            _email.Verify(e => e.SendEmail("paid@example.com", It.Is<string>(s => s.Contains("confirmed")), It.Is<string>(b => b.Contains("Grand Hotel"))), Times.Once);
            _email.Verify(e => e.SendEmail("unpaid@example.com", It.Is<string>(s => s.Contains("not completed")), It.Is<string>(b => b.Contains("not charged"))), Times.Once);
        }

        [Fact]
        public async Task EmailFailure_DoesNotStopReconciliation()
        {
            _payments.Setup(p => p.HasSuccessfulTransactionAsync(It.IsAny<string>())).ReturnsAsync(true);
            _email.Setup(e => e.SendEmail(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>()))
                  .Throws(new Exception("SMTP down"));

            await _service.UpdateOrderStatus();

            VerifyStatus(1, OrderStatus.Awaiting, Times.Once());
            VerifyStatus(2, OrderStatus.Awaiting, Times.Once());
        }

        [Fact]
        public async Task WhenReconciliationFails_NoEmailIsSent()
        {
            _payments.Setup(p => p.HasSuccessfulTransactionAsync(It.IsAny<string>())).ThrowsAsync(new Exception("Braintree down"));

            await _service.UpdateOrderStatus();

            _email.Verify(e => e.SendEmail(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>()), Times.Never);
        }

        private void VerifyStatus(int orderId, OrderStatus status, Times times) =>
            _orders.Verify(o => o.Update(orderId,
                It.Is<UpdateOrderRequest>(r => r.Status == status),
                It.IsAny<CancellationToken>()), times);

        [Fact]
        public async Task PaidOrderBecomesAwaiting_UnpaidOrderIsClosed()
        {
            _payments.Setup(p => p.HasSuccessfulTransactionAsync("1")).ReturnsAsync(true);
            _payments.Setup(p => p.HasSuccessfulTransactionAsync("2")).ReturnsAsync(false);

            await _service.UpdateOrderStatus();

            VerifyStatus(1, OrderStatus.Awaiting, Times.Once());
            VerifyStatus(2, OrderStatus.Closed, Times.Once());
        }

        [Fact]
        public async Task WhenBraintreeFails_OrderStaysPending_AndOthersAreStillProcessed()
        {
            _payments.Setup(p => p.HasSuccessfulTransactionAsync("1")).ThrowsAsync(new Exception("Braintree down"));
            _payments.Setup(p => p.HasSuccessfulTransactionAsync("2")).ReturnsAsync(false);

            await _service.UpdateOrderStatus();

            _orders.Verify(o => o.Update(1, It.IsAny<UpdateOrderRequest>(), It.IsAny<CancellationToken>()), Times.Never);
            VerifyStatus(2, OrderStatus.Closed, Times.Once());
        }

        [Fact]
        public async Task OnlyOrdersOlderThanTimeoutAreReconciled()
        {
            DateTimeOffset? cutoff = null;
            _orders.Setup(o => o.GetStalePendingPayments(It.IsAny<DateTimeOffset>(), It.IsAny<CancellationToken>()))
                   .Callback<DateTimeOffset, CancellationToken>((c, _) => cutoff = c)
                   .ReturnsAsync(new List<Order>());

            await _service.UpdateOrderStatus();

            var age = DateTimeOffset.UtcNow - cutoff!.Value;
            Assert.InRange(age.TotalMinutes, 14.9, 15.1);
        }

        [Fact]
        public async Task StatusTransitionsByDateAreStillApplied()
        {
            await _service.UpdateOrderStatus();

            _orders.Verify(o => o.RefreshStatuses(It.IsAny<DateTimeOffset>(), It.IsAny<CancellationToken>()), Times.Once);
        }
    }
}
