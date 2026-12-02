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

        // The payment can't be older than its order; the margin covers a difference of the clocks.
        private static readonly TimeSpan ClockMargin = TimeSpan.FromMinutes(5);

        public async Task<bool> HasSuccessfulTransactionAsync(string orderId, DateTimeOffset createdAt) =>
            (await FindPayments(CreateGateway(), orderId, createdAt)).Count > 0;

        public async Task<bool> RefundAsync(string orderId, DateTimeOffset createdAt)
        {
            var gateway = CreateGateway();
            var returned = true;

            foreach (var payment in await FindPayments(gateway, orderId, createdAt))
            {
                // Money that has not left the card yet is released by a void, the rest is sent back by a refund.
                var isSettled = payment.Status == TransactionStatus.SETTLED || payment.Status == TransactionStatus.SETTLING;

                var result = isSettled
                    ? await gateway.Transaction.RefundAsync(payment.Id)
                    : await gateway.Transaction.VoidAsync(payment.Id);

                returned &= result.IsSuccess();
            }

            return returned;
        }

        private static async Task<List<Transaction>> FindPayments(IBraintreeGateway gateway, string orderId, DateTimeOffset createdAt)
        {
            var transactions = await gateway.Transaction.SearchAsync(new TransactionSearchRequest()
                .OrderId.Is(orderId)
                .CreatedAt.GreaterThanOrEqualTo((createdAt - ClockMargin).UtcDateTime));

            var payments = new List<Transaction>();

            foreach (Transaction transaction in transactions)
            {
                if (transaction.Type == TransactionType.SALE &&
                    SuccessfulStatuses.Contains(transaction.Status) &&
                    transaction.RefundIds is not { Count: > 0 }) payments.Add(transaction);
            }

            return payments;
        }
    }
}
