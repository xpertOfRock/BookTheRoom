using Braintree;

namespace Application.Interfaces
{
    public interface IPaymentService
    {
        IBraintreeGateway CreateGateway();
        IBraintreeGateway GetGateway();

        // True if Braintree has a successful (authorized or settling/settled) transaction for the order.
        Task<bool> HasSuccessfulTransactionAsync(string orderId);
    }
}
