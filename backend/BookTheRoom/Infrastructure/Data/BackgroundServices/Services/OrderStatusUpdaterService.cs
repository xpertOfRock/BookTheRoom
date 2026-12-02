using Application.Messaging;
using Microsoft.Extensions.Logging;

namespace Infrastructure.Data.BackgroundServices.Services
{
    public class OrderStatusUpdaterService(
        IUnitOfWork unitOfWork,
        IPaymentService paymentService,
        IOrderTransitionService transitions,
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
                    var paid = await paymentService.HasSuccessfulTransactionAsync(order.Id.ToString(), order.CreatedAt);

                    var (newStatus, reason) = paid
                        ? (OrderStatus.Awaiting, OrderChangeReason.PaymentReconciled)
                        : (OrderStatus.Closed, OrderChangeReason.PaymentNotReceived);

                    // The guest is e-mailed by the consumer of the event stored with the new status. If several
                    // API instances check the same order, only one wins the transition and only one event exists.
                    if (await transitions.TryTransitionAsync(order.Id, OrderStatus.PendingPayment, newStatus, reason, token))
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
