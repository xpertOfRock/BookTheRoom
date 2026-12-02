namespace Application.Interfaces
{
    public interface IOrderRepository
    {
        Task<List<Order>> GetAll(GetOrdersRequest request, CancellationToken token = default);
        Task<Dictionary<Order, (Hotel, Room)>> GetAllUserOrders(string userId, GetOrdersRequest request, CancellationToken token = default);
        Task<List<Order>?> GetActiveOrders(CancellationToken token = default);
        Task<List<Order>?> GetExpiredOrders(CancellationToken token = default);
        //Task<Order> GetById(int id);
        Task<IResult> Add(Order order, CancellationToken token = default);
        Task Update(int id, UpdateOrderRequest request, CancellationToken token = default);
        Task<List<int>> GetBookedRoomNumbers(int hotelId, DateTimeOffset checkIn, DateTimeOffset checkOut, CancellationToken token = default);
        // Bookings that still hold a room (Active, Awaiting, PendingPayment) of a hotel or one of its rooms.
        Task<int> CountActiveBookings(int hotelId, int? roomNumber = null, CancellationToken token = default);
        Task<List<Order>> GetStalePendingPayments(DateTimeOffset createdBefore, CancellationToken token = default);
        Task<int> RefreshStatuses(DateTimeOffset today, CancellationToken token = default);
    }
}
