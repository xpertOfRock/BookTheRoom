using Microsoft.Extensions.Logging;

namespace Infrastructure.Data.BackgroundServices.Services
{
    public class OrderStatusUpdaterService(
        IUnitOfWork unitOfWork,
        IPaymentService paymentService,
        ILogger<OrderStatusUpdaterService> logger) : IOrderStatusUpdaterService
    {
        // A normal checkout finishes in seconds; an order still PendingPayment after this
        // means the request died between reserving the room and recording the payment result.
        private static readonly TimeSpan PendingPaymentTimeout = TimeSpan.FromMinutes(15);

        public async Task UpdateOrderStatus(CancellationToken token = default)
        {
            await ReconcilePendingPayments(token);

            var today = new DateTimeOffset(DateTime.UtcNow.Date, TimeSpan.Zero);

            await unitOfWork.Orders.RefreshStatuses(today, token);
        }

        // Ask Braintree whether stale PendingPayment orders were actually paid:
        // paid -> Awaiting, not paid -> Closed (releases the room).
        private async Task ReconcilePendingPayments(CancellationToken token)
        {
            var staleOrders = await unitOfWork.Orders.GetStalePendingPayments(
                DateTimeOffset.UtcNow - PendingPaymentTimeout, token);

            foreach (var order in staleOrders)
            {
                try
                {
                    var paid = await paymentService.HasSuccessfulTransactionAsync(order.Id.ToString());

                    var newStatus = paid ? OrderStatus.Awaiting : OrderStatus.Closed;

                    await unitOfWork.Orders.Update(order.Id, new UpdateOrderRequest(newStatus), token);

                    logger.LogWarning("Reconciled stale order {OrderId}: PendingPayment -> {Status}", order.Id, newStatus);
                }
                catch (Exception ex) when (ex is not OperationCanceledException)
                {
                    // Braintree or DB unavailable: leave the order pending and retry on the next run.
                    logger.LogError(ex, "Failed to reconcile payment for order {OrderId}", order.Id);
                }
            }
        }
    }
}
