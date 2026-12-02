namespace Application.Interfaces
{
    public interface IOrderRepository
    {
        Task<List<Order>> GetAll(GetOrdersRequest request, CancellationToken token = default);
        Task<Dictionary<Order, (Hotel, Room)>> GetAllUserOrders(string userId, GetOrdersRequest request, CancellationToken token = default);
        Task<List<Order>?> GetActiveOrders(CancellationToken token = default);
        Task<List<Order>?> GetExpiredOrders(CancellationToken token = default);
        // Throws EntityNotFoundException if there is no such order.
        Task<Order> GetById(int orderId, CancellationToken token = default);
        Task<IResult> Add(Order order, CancellationToken token = default);
        // Compare-and-set: returns the updated order, or null if it is not in the "from" status anymore.
        // Call IOrderTransitionService instead of this method, otherwise no event is published.
        Task<Order?> TryChangeStatus(int orderId, OrderStatus from, OrderStatus to, CancellationToken token = default);
        Task<List<int>> GetBookedRoomNumbers(int hotelId, DateTimeOffset checkIn, DateTimeOffset checkOut, CancellationToken token = default);
        // Bookings that still hold a room (Active, Awaiting, PendingPayment) of a hotel or one of its rooms.
        Task<int> CountActiveBookings(int hotelId, int? roomNumber = null, CancellationToken token = default);
        Task<List<Order>> GetStalePendingPayments(DateTimeOffset createdBefore, CancellationToken token = default);
        Task<Order?> GetByChannelReservation(Guid reservationId, CancellationToken token = default);
        Task<int> RefreshStatuses(DateTimeOffset today, CancellationToken token = default);
    }
}
