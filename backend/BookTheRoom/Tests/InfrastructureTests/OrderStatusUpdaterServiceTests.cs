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
        private readonly OrderStatusUpdaterService _service;

        public OrderStatusUpdaterServiceTests()
        {
            _unitOfWork.Setup(u => u.Orders).Returns(_orders.Object);

            _orders.Setup(o => o.GetStalePendingPayments(It.IsAny<DateTimeOffset>(), It.IsAny<CancellationToken>()))
                   .ReturnsAsync(new List<Order>
                   {
                       new() { Id = 1, Status = OrderStatus.PendingPayment },
                       new() { Id = 2, Status = OrderStatus.PendingPayment }
                   });

            _service = new OrderStatusUpdaterService(
                _unitOfWork.Object, _payments.Object, NullLogger<OrderStatusUpdaterService>.Instance);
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
