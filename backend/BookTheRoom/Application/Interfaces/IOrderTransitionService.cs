using Application.Messaging;

namespace Application.Interfaces
{
    /// <summary>The only way to change the status of an existing order and announce it.</summary>
    public interface IOrderTransitionService
    {
        /// <summary>
        /// Moves the order from -> to and stores the event in one transaction. Returns false when the order
        /// is no longer in the "from" status, i.e. somebody else has already processed it.
        /// </summary>
        Task<bool> TryTransitionAsync(int orderId, OrderStatus from, OrderStatus to, OrderChangeReason reason, CancellationToken token = default);
    }
}
