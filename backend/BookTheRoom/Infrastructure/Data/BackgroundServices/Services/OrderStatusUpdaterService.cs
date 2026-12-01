using Microsoft.Extensions.Logging;

namespace Infrastructure.Data.BackgroundServices.Services
{
    public class OrderStatusUpdaterService(
        IUnitOfWork unitOfWork,
        IPaymentService paymentService,
        IEmailService emailService,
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
                bool paid;
                try
                {
                    paid = await paymentService.HasSuccessfulTransactionAsync(order.Id.ToString());

                    var newStatus = paid ? OrderStatus.Awaiting : OrderStatus.Closed;

                    await unitOfWork.Orders.Update(order.Id, new UpdateOrderRequest(newStatus), token);

                    logger.LogWarning("Reconciled stale order {OrderId}: PendingPayment -> {Status}", order.Id, newStatus);
                }
                catch (Exception ex) when (ex is not OperationCanceledException)
                {
                    // Braintree or DB unavailable: leave the order pending and retry on the next run.
                    logger.LogError(ex, "Failed to reconcile payment for order {OrderId}", order.Id);
                    continue;
                }

                // The guest saw "we're confirming your payment" and may have no account to check:
                // tell them the outcome. A mail failure must not undo the reconciled status.
                await NotifyGuest(order, paid, token);
            }
        }

        private async Task NotifyGuest(Order order, bool paid, CancellationToken token)
        {
            if (string.IsNullOrWhiteSpace(order.Email)) return;

            try
            {
                var hotelName = await GetHotelName(order.HotelId, token);
                var dates = $"{order.CheckIn:dd.MM.yyyy} – {order.CheckOut:dd.MM.yyyy}";

                var (subject, body) = paid
                    ? ($"Order No. {order.Id} is confirmed",
                       $"Good news! Your payment for order No. {order.Id} has been confirmed.\n\n" +
                       $"Hotel: {hotelName}\nRoom No.: {order.RoomNumber}\nDates: {dates}\n" +
                       $"Overall price: {Math.Round(order.OverallPrice, 2)}\n\nHave a nice stay!")
                    : ($"Order No. {order.Id} was not completed",
                       $"We could not confirm the payment for order No. {order.Id} ({hotelName}, {dates}).\n\n" +
                       "Your card was not charged and the room has been released. " +
                       "You are welcome to book again on BookTheRoom.");

                emailService.SendEmail(order.Email, subject, body);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                logger.LogError(ex, "Failed to send reconciliation e-mail for order {OrderId}", order.Id);
            }
        }

        private async Task<string> GetHotelName(int hotelId, CancellationToken token)
        {
            try
            {
                var hotel = await unitOfWork.Hotels.GetById(hotelId, token);
                return hotel?.Name ?? "your hotel";
            }
            catch (EntityNotFoundException)
            {
                return "your hotel";
            }
        }
    }
}
