using Application.Settings;
using Braintree;
using Microsoft.Extensions.Options;

namespace Application.ExternalServices
{
    public class PaymentService : IPaymentService
    {
        // The SDK default is 60 s. A checkout request should fail fast instead; a timeout is
        // treated as "outcome unknown" and resolved by the background reconciliation.
        private const int RequestTimeoutMs = 20_000;

        private readonly BraintreeSettings _options;
        public PaymentService(IOptions<BraintreeSettings> options)
        {
            _options = options.Value;
        }
        public IBraintreeGateway CreateGateway()
        {
            var newGateway = new BraintreeGateway()
            {
                Environment = Braintree.Environment.SANDBOX,
                MerchantId = _options.MerchantId,
                PublicKey = _options.PublicKey,
                PrivateKey = _options.PrivateKey
            };

            newGateway.Configuration.Timeout = RequestTimeoutMs;

            return newGateway;
        }

        public IBraintreeGateway GetGateway()
        {
            return CreateGateway();
        }

        private static readonly TransactionStatus[] SuccessfulStatuses =
        {
            TransactionStatus.AUTHORIZED,
            TransactionStatus.SUBMITTED_FOR_SETTLEMENT,
            TransactionStatus.SETTLEMENT_PENDING,
            TransactionStatus.SETTLING,
            TransactionStatus.SETTLED,
            TransactionStatus.SETTLEMENT_CONFIRMED
        };

        public async Task<bool> HasSuccessfulTransactionAsync(string orderId)
        {
            var transactions = await CreateGateway().Transaction.SearchAsync(
                new TransactionSearchRequest().OrderId.Is(orderId));

            foreach (Transaction transaction in transactions)
            {
                if (SuccessfulStatuses.Contains(transaction.Status)) return true;
            }

            return false;
        }
    }
}
