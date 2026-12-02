using Braintree;

namespace Application.Interfaces
{
    public interface IPaymentService
    {
        IBraintreeGateway CreateGateway();
        IBraintreeGateway GetGateway();

        // True if Braintree has a successful (authorized or settling/settled) and not refunded payment for the order.
        // createdAt: when the order was made. Order numbers repeat after the database is recreated,
        // and an old payment with the same number must not confirm a new order.
        Task<bool> HasSuccessfulTransactionAsync(string orderId, DateTimeOffset createdAt);

        // Returns the money of the order. True if there is nothing left to return.
        Task<bool> RefundAsync(string orderId, DateTimeOffset createdAt);
    }
}
