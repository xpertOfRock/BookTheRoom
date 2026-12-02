using Application.Exceptions;
using Application.Messaging;
using Application.UseCases.Commands.Order;

namespace Application.UseCases.Handlers.CommandHandlers.Order
{
    public class UpdateOrderCommandHandler(IUnitOfWork unitOfWork, IOrderTransitionService transitions)
        : ICommandHandler<UpdateOrderCommand, Unit>
    {
        public async Task<Unit> Handle(UpdateOrderCommand request, CancellationToken cancellationToken)
        {
            var order = await unitOfWork.Orders.GetById(request.Id, cancellationToken);

            if (order.Status == request.Request.Status) return Unit.Value;

            var changed = await transitions.TryTransitionAsync(
                order.Id, order.Status, request.Request.Status, OrderChangeReason.Manual, cancellationToken);

            return changed
                ? Unit.Value
                : throw new ConcurrencyConflictException("The order was changed by somebody else. Reload it and try again.");
        }
    }
}
