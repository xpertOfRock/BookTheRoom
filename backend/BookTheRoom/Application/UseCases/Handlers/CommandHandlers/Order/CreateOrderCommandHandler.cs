using Application.Exceptions;
using Application.Messaging;
using Application.UseCases.Commands.Order;
using Braintree;
using Microsoft.Extensions.Logging;

namespace Application.UseCases.Handlers.CommandHandlers.Order
{
    public class CreateOrderCommandHandler(
        IUnitOfWork unitOfWork,
        IPaymentService paymentService,
        IOrderTransitionService transitions,
        ILogger<CreateOrderCommandHandler> logger)
        : ICommandHandler<CreateOrderCommand, IResult>
    {
        private const decimal COEF = 1.05m;

        public async Task<IResult> Handle(CreateOrderCommand command, CancellationToken cancellationToken)
        {
            // Step 1: reserve the room (status PendingPayment). Double booking is prevented by the
            // EX_Orders_NoOverlappingBookings exclusion constraint in the database, so plain
            // Read Committed is enough. The external payment call is deliberately NOT made inside
            // this transaction (see step 2).
            var reservation = await ReserveRoom(command, cancellationToken);

            if (reservation.Error is not null) return reservation.Error;

            var order = reservation.Order!;

            // Step 2: charge the card. The order is already committed and holds the room,
            // so a successful payment can never be lost because of a failed DB commit.
            IResult paymentResult;
            try
            {
                paymentResult = await ProcessPayment(order.Id.ToString(), order.OverallPrice, command.Request.NonceFromClient);
            }
            catch (Exception ex) when (IsRejectedBeforeProcessing(ex))
            {
                // Outcome KNOWN: Braintree rejected the request itself (bad credentials, rate limit,
                // invalid nonce...), so no money was taken. Release the room right away instead of
                // blocking it (including for this user's retry) until reconciliation runs.
                logger.LogError(ex, "Payment request for order {OrderId} was rejected by Braintree.", order.Id);
                await TryCloseOrder(order.Id);
                return new Fail(
                    "The payment could not be processed right now. Your card was not charged. Please try again later.",
                    ErrorStatuses.ValidationError);
            }
            catch (Exception ex)
            {
                // Outcome UNKNOWN (timeout, connection drop, 5xx): Braintree may have charged the card
                // even though we got no response. Do not close the order: it stays PendingPayment and
                // the background reconciliation asks Braintree by OrderId and confirms or closes it.
                logger.LogError(ex, "Payment outcome for order {OrderId} is unknown; left for reconciliation.", order.Id);

                return new Fail(
                    "We could not confirm the payment. If it went through, the booking will be confirmed " +
                    "automatically in about 15–20 minutes; otherwise it will be released.",
                    ErrorStatuses.UnhandledError);
            }

            if (!paymentResult.IsSuccess)
            {
                // Outcome KNOWN: Braintree declined the payment, so the room can be released now.
                // Even if closing fails, the user must see the decline reason (reconciliation will close it).
                await TryCloseOrder(order.Id);
                return paymentResult;
            }

            // The card is charged. The status and the "order.confirmed" event are committed together, and the
            // e-mail is sent by the consumer of that event, so it can't be lost if the process dies here.
            // If this update fails, the order stays PendingPayment and the background reconciliation confirms
            // it with Braintree later, so the user must not get an error for a successful payment.
            // CancellationToken.None: a closed browser tab must not stop us from recording the payment.
            try
            {
                var confirmed = await transitions.TryTransitionAsync(
                    order.Id, OrderStatus.PendingPayment, OrderStatus.Awaiting, OrderChangeReason.PaymentSucceeded, CancellationToken.None);

                if (!confirmed)
                    logger.LogError("Order {OrderId} was paid, but it was no longer PendingPayment.", order.Id);
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Order {OrderId} was paid but could not be marked as Awaiting; reconciliation will retry.", order.Id);
            }

            return new Success(order.Id.ToString());
        }

        private async Task<Reservation> ReserveRoom(CreateOrderCommand command, CancellationToken cancellationToken)
        {
            await unitOfWork.BeginTransactionAsync();

            try
            {
                // Sequential on purpose: DbContext does not support parallel operations.
                var hotel = await unitOfWork.Hotels.GetById(command.HotelId, cancellationToken);

                var room = await unitOfWork.Rooms.GetById(command.HotelId, command.Number, cancellationToken);

                if (room is null || hotel is null)
                {
                    await unitOfWork.RollbackAsync();
                    return Reservation.Failed(new Fail("[Post Order] Hotel or Room is null", ErrorStatuses.NotFoundError));
                }

                var duration = command.Request.CheckOut.Subtract(command.Request.CheckIn);
                int days = (int)Math.Ceiling(duration.TotalDays);

                var (extras, missing) = ChooseExtras(hotel, command.Request.Extras, days);

                if (missing is not null)
                {
                    await unitOfWork.RollbackAsync();
                    return Reservation.Failed(new Fail($"The hotel does not offer {missing}.", ErrorStatuses.ValidationError));
                }

                // The service fee is taken from the room price only; the extras cost what the hotel asks.
                var overallPrice = days * room.Price * COEF + extras.Sum(e => e.Price);

                var order = new Core.Entities.Order
                {
                    Email = command.Request.Email,
                    Phone = command.Request.Number,
                    FirstName = command.Request.FirstName,
                    LastName = command.Request.LastName,
                    CreatedAt = DateTime.UtcNow,
                    CheckIn = command.Request.CheckIn.Date.ToUniversalTime(),
                    CheckOut = command.Request.CheckOut.ToUniversalTime(),
                    OverallPrice = overallPrice,
                    UserId = command.UserId,
                    HotelId = command.HotelId,
                    RoomNumber = command.Number,
                    Extras = extras,
                    Status = OrderStatus.PendingPayment
                };

                var addResult = await unitOfWork.Orders.Add(order, cancellationToken);

                if (!addResult.IsSuccess)
                {
                    await unitOfWork.RollbackAsync();
                    return Reservation.Failed(addResult);
                }

                // The first save generates order.Id, which the event needs; both are in one transaction.
                await unitOfWork.SaveChangesAsync(cancellationToken);

                unitOfWork.Outbox.Add(OrderEvent.From(order, order.Status, OrderChangeReason.Reserved));

                await unitOfWork.SaveChangesAsync(cancellationToken);

                await unitOfWork.CommitAsync();

                return new Reservation(order, null);
            }
            catch (ConcurrencyConflictException)
            {
                // A concurrent booking of the same room won the race (exclusion constraint violation).
                await unitOfWork.RollbackAsync();
                return Reservation.Failed(new Fail("Room is already booked for the selected dates.", ErrorStatuses.ConflictError));
            }
            catch (Exception ex)
            {
                await unitOfWork.RollbackAsync();
                throw new InvalidOperationException("An error occurred while processing the order.", ex);
            }
        }

        // The paid facilities the guest asked for, priced by the hotel. A facility that is included in the room price
        // costs nothing and is not stored; one the hotel doesn't offer at all is returned as missing.
        private static (List<OrderExtra> Extras, HotelService? Missing) ChooseExtras(Core.Entities.Hotel hotel, IReadOnlyList<HotelService>? requested, int nights)
        {
            var extras = new List<OrderExtra>();

            foreach (var type in (requested ?? []).Distinct())
            {
                var service = hotel.Services?.FirstOrDefault(s => s.Type == type);

                if (service is null) return ([], type);

                if (service.Price > 0) extras.Add(new OrderExtra { Type = type, Price = service.PriceForStay(nights) });
            }

            return (extras, null);
        }

        // Releases the room after a payment that certainly did not go through. A DB error here must
        // not hide the payment result from the user: the order stays PendingPayment and the
        // background reconciliation closes it later.
        private async Task TryCloseOrder(int orderId)
        {
            try
            {
                await transitions.TryTransitionAsync(
                    orderId, OrderStatus.PendingPayment, OrderStatus.Closed, OrderChangeReason.PaymentDeclined, CancellationToken.None);
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Could not close unpaid order {OrderId}; reconciliation will close it.", orderId);
            }
        }

        // Braintree errors that mean the request was refused before any money was moved.
        // Everything else (timeouts, 5xx, network errors) leaves the outcome unknown.
        private static bool IsRejectedBeforeProcessing(Exception ex) => ex is
            Braintree.Exceptions.AuthenticationException or
            Braintree.Exceptions.AuthorizationException or
            Braintree.Exceptions.ConfigurationException or
            Braintree.Exceptions.NotFoundException or
            Braintree.Exceptions.TooManyRequestsException or
            Braintree.Exceptions.UpgradeRequiredException or
            Braintree.Exceptions.InvalidSignatureException or
            Braintree.Exceptions.InvalidChallengeException or
            Braintree.Exceptions.PaymentMethodNonceRequestInvalidException or
            Braintree.Exceptions.TestOperationPerformedInProductionException;

        private async Task<IResult> ProcessPayment(string orderId, decimal price, string nonceFromClient)
        {
            var gateway = paymentService.CreateGateway();

            var request = new TransactionRequest
            {
                Amount = price,
                OrderId = orderId,
                PaymentMethodNonce = nonceFromClient,
                Options = new TransactionOptionsRequest
                {
                    SubmitForSettlement = true,
                    SkipCvv = false
                }
            };

            var transactionResult = await gateway.Transaction.SaleAsync(request);

            IResult result = transactionResult.IsSuccess()
                ? new Success("[Post Order] Paymemt successfully processed & order success")
                : new Fail("[Post order] Card details are invalid or not enough funds on given card.", ErrorStatuses.ValidationError);

            return result;
        }

        private sealed record Reservation(Core.Entities.Order? Order, IResult? Error)
        {
            public static Reservation Failed(IResult error) => new(null, error);
        }
    }
}
