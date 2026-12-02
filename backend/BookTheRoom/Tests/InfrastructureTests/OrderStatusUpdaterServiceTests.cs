using Application.Interfaces;
using Application.Messaging;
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
        private readonly Mock<IOrderTransitionService> _transitions = new();
        private readonly OrderStatusUpdaterService _service;

        public OrderStatusUpdaterServiceTests()
        {
            _unitOfWork.Setup(u => u.Orders).Returns(_orders.Object);
            _transitions.Setup(t => t.TryTransitionAsync(It.IsAny<int>(), It.IsAny<OrderStatus>(), It.IsAny<OrderStatus>(),
                            It.IsAny<OrderChangeReason>(), It.IsAny<CancellationToken>()))
                        .ReturnsAsync(true);

            _orders.Setup(o => o.GetStalePendingPayments(It.IsAny<DateTimeOffset>(), It.IsAny<CancellationToken>()))
                   .ReturnsAsync(new List<Order>
                   {
                       new() { Id = 1, HotelId = 7, Email = "paid@example.com", Status = OrderStatus.PendingPayment },
                       new() { Id = 2, HotelId = 7, Email = "unpaid@example.com", Status = OrderStatus.PendingPayment }
                   });

            _service = new OrderStatusUpdaterService(
                _unitOfWork.Object, _payments.Object, _transitions.Object, NullLogger<OrderStatusUpdaterService>.Instance);
        }

        private void VerifyTransition(int orderId, OrderStatus to, OrderChangeReason reason) =>
            _transitions.Verify(t => t.TryTransitionAsync(orderId, OrderStatus.PendingPayment, to, reason,
                It.IsAny<CancellationToken>()), Times.Once);

        [Fact]
        public async Task PaidOrderBecomesAwaiting_UnpaidOrderIsClosed()
        {
            _payments.Setup(p => p.HasSuccessfulTransactionAsync("1", It.IsAny<DateTimeOffset>())).ReturnsAsync(true);
            _payments.Setup(p => p.HasSuccessfulTransactionAsync("2", It.IsAny<DateTimeOffset>())).ReturnsAsync(false);

            await _service.UpdateOrderStatus();

            VerifyTransition(1, OrderStatus.Awaiting, OrderChangeReason.PaymentReconciled);
            VerifyTransition(2, OrderStatus.Closed, OrderChangeReason.PaymentNotReceived);
        }

        [Fact]
        public async Task WhenBraintreeFails_OrderStaysPending_AndOthersAreStillProcessed()
        {
            _payments.Setup(p => p.HasSuccessfulTransactionAsync("1", It.IsAny<DateTimeOffset>())).ThrowsAsync(new Exception("Braintree down"));
            _payments.Setup(p => p.HasSuccessfulTransactionAsync("2", It.IsAny<DateTimeOffset>())).ReturnsAsync(false);

            await _service.UpdateOrderStatus();

            _transitions.Verify(t => t.TryTransitionAsync(1, It.IsAny<OrderStatus>(), It.IsAny<OrderStatus>(),
                It.IsAny<OrderChangeReason>(), It.IsAny<CancellationToken>()), Times.Never);
            VerifyTransition(2, OrderStatus.Closed, OrderChangeReason.PaymentNotReceived);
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
