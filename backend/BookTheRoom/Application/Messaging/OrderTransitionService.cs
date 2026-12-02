namespace Application.Messaging
{
    public class OrderTransitionService(IUnitOfWork unitOfWork) : IOrderTransitionService
    {
        public async Task<bool> TryTransitionAsync(
            int orderId, OrderStatus from, OrderStatus to, OrderChangeReason reason, CancellationToken token = default)
        {
            await unitOfWork.BeginTransactionAsync();

            try
            {
                var order = await unitOfWork.Orders.TryChangeStatus(orderId, from, to, token);

                if (order is null)
                {
                    await unitOfWork.RollbackAsync();
                    return false;
                }

                unitOfWork.Outbox.Add(OrderEvent.From(order, to, reason));

                await unitOfWork.SaveChangesAsync(token);
                await unitOfWork.CommitAsync();

                return true;
            }
            catch
            {
                await unitOfWork.RollbackAsync();
                throw;
            }
        }
    }
}
