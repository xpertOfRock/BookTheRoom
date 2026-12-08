namespace Application.Messaging
{
    /// <summary>E-mails the guest about the outcome of the booking.</summary>
    public class OrderNotificationHandler(IUnitOfWork unitOfWork, IEmailService emailService) : IMessageHandler
    {
        public async Task HandleAsync(MessageEnvelope message, CancellationToken token = default)
        {
            var orderEvent = MessageJson.Deserialize<OrderEvent>(message.Payload);

            // A declined payment is shown on the checkout page right away; manual changes are not announced.
            if (orderEvent.Reason is not (OrderChangeReason.PaymentSucceeded
                or OrderChangeReason.PaymentReconciled
                or OrderChangeReason.PaymentNotReceived)) return;

            var order = await unitOfWork.Orders.GetById(orderEvent.OrderId, token);

            if (string.IsNullOrWhiteSpace(order.Email)) return;

            var hotel = await unitOfWork.Hotels.GetById(order.HotelId, token);

            var (subject, body) = orderEvent.Reason == OrderChangeReason.PaymentNotReceived
                ? NotCompleted(order, hotel)
                : Confirmed(order, hotel);

            emailService.SendEmail(order.Email, subject, body);
        }

        private static (string Subject, string Body) Confirmed(Order order, Hotel? hotel) => (
            $"Order No. {order.Id} is confirmed",
            "Thanks for choosing Book The Room!\n\n" +
            "Your payment is confirmed and the room is booked.\n\n" +
            $"Hotel: {hotel?.Name ?? "your hotel"}\n" +
            (hotel?.Address is null ? "" : $"Address: {hotel.Address.ToString()}\n") +
            $"Room No.: {order.RoomNumber}\n" +
            $"Check-in: {order.CheckIn:dd.MM.yyyy}\n" +
            $"Check-out: {order.CheckOut:dd.MM.yyyy}\n" +
            (order.Extras.Count == 0 ? "" : $"Extras: {string.Join(", ", order.Extras.Select(e => $"{e.Type} ({Math.Round(e.Price, 2)})"))}\n") +
            $"Overall price: {Math.Round(order.OverallPrice, 2)}\n\n" +
            "Have a nice stay!");

        private static (string Subject, string Body) NotCompleted(Order order, Hotel? hotel) => (
            $"Order No. {order.Id} was not completed",
            $"We could not confirm the payment for order No. {order.Id} " +
            $"({hotel?.Name ?? "your hotel"}, {order.CheckIn:dd.MM.yyyy} – {order.CheckOut:dd.MM.yyyy}).\n\n" +
            "Your card was not charged and the room has been released. You are welcome to book again on BookTheRoom.");
    }
}
