using Application.Exceptions;
using Npgsql;

namespace Infrastructure.Data.Repositories
{
    public class OrderRepository(ApplicationDbContext context) : IOrderRepository
    {
        public async Task<IResult> Add(Order order, CancellationToken token = default)
        {
            // Fast path with a friendly error. The real guarantee against double booking is the
            // EX_Orders_NoOverlappingBookings exclusion constraint: if two requests pass this check
            // concurrently, the second INSERT fails (23P01) and is reported as a conflict.
            bool hasConflict = await context.Orders.AnyAsync(
                o => o.HotelId == order.HotelId &&
                     o.RoomNumber == order.RoomNumber &&
                     OrderStatuses.HoldingRoom.Contains(o.Status) &&
                     o.CheckIn < order.CheckOut &&
                     o.CheckOut > order.CheckIn,
                token);

            if (hasConflict)
                return new Fail(
                    "Room is already booked for the selected dates.",
                    ErrorStatuses.ConflictError);

            await context.Orders.AddAsync(order, token);
            return new Success("Entity 'Order' was created successfully.");
        }

        public async Task<List<int>> GetBookedRoomNumbers(int hotelId, DateTimeOffset checkIn, DateTimeOffset checkOut, CancellationToken token = default)
        {
            // Same overlap rule as Add and the exclusion constraint: [CheckIn, CheckOut).
            return await context.Orders
                .Where(o => o.HotelId == hotelId &&
                            OrderStatuses.HoldingRoom.Contains(o.Status) &&
                            o.CheckIn < checkOut &&
                            o.CheckOut > checkIn)
                .Select(o => o.RoomNumber)
                .Distinct()
                .ToListAsync(token);
        }

        public Task<int> CountActiveBookings(int hotelId, int? roomNumber = null, CancellationToken token = default)
        {
            return context.Orders.CountAsync(
                o => o.HotelId == hotelId &&
                     (roomNumber == null || o.RoomNumber == roomNumber) &&
                     OrderStatuses.HoldingRoom.Contains(o.Status),
                token);
        }

        public async Task<List<Order>> GetStalePendingPayments(DateTimeOffset createdBefore, CancellationToken token = default)
        {
            return await context.Orders
                .Where(o => o.Status == OrderStatus.PendingPayment && o.CreatedAt < createdBefore)
                .AsNoTracking()
                .ToListAsync(token);
        }

        public Task<Order?> GetByChannelReservation(Guid reservationId, CancellationToken token = default)
        {
            return context.Orders.AsNoTracking().FirstOrDefaultAsync(o => o.ChannelReservationId == reservationId, token);
        }

        public async Task<List<Order>?> GetActiveOrders(CancellationToken token = default)
        {
            return await context.Orders
                     .Where(o => o.Status == OrderStatus.Active)
                     .AsNoTracking()
                     .ToListAsync(token);
        }

        public async Task<List<Order>> GetAll(GetOrdersRequest request, CancellationToken token = default)
        {
            var query = context.Orders
                .Where(o => string.IsNullOrWhiteSpace(request.Search) ||
                            o.Status.ToString().ToLower().Contains(request.Search.ToLower()))
                .AsNoTracking();

            Expression<Func<Order, object>> selectorKey = request.SortItem?.ToLower() switch
            {
                "price" => order => order.OverallPrice,
                "status" => order => order.Status.ToString(),
                "date" => order => order.CreatedAt,
                _ => order => order.Id,
            };

            query = request.SortOrder == "desc"
                 ? query = query.OrderByDescending(selectorKey)
                 : query = query.OrderBy(selectorKey);


            return await query.ToListAsync(token);
        }

        // What a guest may type to find orders by status: the names shown in the profile
        // (frontend/src/constants/orderStatuses.js) and the names of the enum.
        // The status names shown on the site, in English and Ukrainian, lower case.
        private static readonly Dictionary<OrderStatus, string[]> StatusNames = new()
        {
            [OrderStatus.Active] = ["active", "триває"],
            [OrderStatus.Awaiting] = ["upcoming", "awaiting", "майбутнє"],
            [OrderStatus.Completed] = ["completed", "завершено"],
            [OrderStatus.Closed] = ["cancelled", "closed", "скасовано"],
            [OrderStatus.PendingPayment] = ["confirming payment", "pendingpayment", "підтвердження оплати"],
        };

        public async Task<Dictionary<Order, (Hotel, Room)>> GetAllUserOrders(string userId, GetOrdersRequest request, CancellationToken token = default)
        {            
            var ordersQuery = context.Orders
                .Include(o => o.Extras)
                .Where(o => o.UserId == userId)
                .AsNoTracking();

            // The search matches the hotel (name, country, region, city) OR the status of the order.
            var search = request.Search?.Trim().ToLower();

            if (!string.IsNullOrEmpty(search))
            {
                var matchingHotels = context.Hotels
                    .Where(h =>
                        h.Name.ToLower().Contains(search) ||
                        (h.Address != null && (
                            h.Address.Country.ToLower().Contains(search) ||
                            h.Address.State.ToLower().Contains(search) ||
                            h.Address.City.ToLower().Contains(search))))
                    .Select(h => h.Id);

                // Status.ToString() can't be translated to SQL, so the matching statuses are found here.
                var matchingStatuses = StatusNames
                    .Where(x => x.Value.Any(name => name.Contains(search)))
                    .Select(x => x.Key)
                    .ToList();

                ordersQuery = ordersQuery.Where(o =>
                    matchingStatuses.Contains(o.Status) || matchingHotels.Contains(o.HotelId));
            }

            var query = from o in ordersQuery
                        join h in context.Hotels.Include(h => h.Address).Include(h => h.Services) on o.HotelId equals h.Id
                        join r in context.Rooms on new { o.HotelId, Number = o.RoomNumber } equals new { r.HotelId, r.Number }
                        select new { Order = o, Hotel = h, Room = r };

            query = request.SortOrder == "desc"
                ? request.SortItem?.ToLower() switch
                {
                    "price" => query.OrderByDescending(x => x.Order.OverallPrice),
                    "status" => query.OrderByDescending(x => (int)x.Order.Status),
                    "date" => query.OrderByDescending(x => x.Order.CreatedAt),
                    _ => query.OrderByDescending(x => x.Order.Id),
                }
                : request.SortItem?.ToLower() switch
                {
                    "price" => query.OrderBy(x => x.Order.OverallPrice),
                    "status" => query.OrderBy(x => (int)x.Order.Status),
                    "date" => query.OrderBy(x => x.Order.CreatedAt),
                    _ => query.OrderBy(x => x.Order.Id),
                };

            return await query.ToDictionaryAsync(x => x.Order, x => (x.Hotel, x.Room), token);
        }

        public async Task<Order> GetById(int orderId, CancellationToken token = default)
        {
            var order = await context.Orders
                .Include(o => o.Extras)
                .AsNoTracking()
                .FirstOrDefaultAsync(o => o.Id == orderId, token);

            if(order is null)
            {
                throw new EntityNotFoundException<Order>();
            }

            return order;
        }

        public async Task<List<Order>?> GetExpiredOrders(CancellationToken token = default)
        {
            var expiredOrders = await context.Orders
                .Where(o =>
                       o.CheckOut < DateTime.UtcNow &&
                       o.Status != OrderStatus.Completed)
                .AsNoTracking()
                .ToListAsync(token);

            return expiredOrders;
        }

        // Bulk status transitions by date, executed as two UPDATE statements in the database
        // instead of loading every order into memory.
        public async Task<int> RefreshStatuses(DateTimeOffset today, CancellationToken token = default)
        {
            var completed = await context.Orders
                .Where(o => (o.Status == OrderStatus.Active || o.Status == OrderStatus.Awaiting) &&
                            o.CheckOut <= today)
                .ExecuteUpdateAsync(e => e.SetProperty(o => o.Status, OrderStatus.Completed), token);

            var activated = await context.Orders
                .Where(o => o.Status == OrderStatus.Awaiting &&
                            o.CheckIn <= today &&
                            o.CheckOut > today)
                .ExecuteUpdateAsync(e => e.SetProperty(o => o.Status, OrderStatus.Active), token);

            return completed + activated;
        }

        public async Task<Order?> TryChangeStatus(int orderId, OrderStatus from, OrderStatus to, CancellationToken token = default)
        {
            try
            {
                var affectedRows = await context.Orders
                    .Where(o => o.Id == orderId && o.Status == from)
                    .ExecuteUpdateAsync(e => e.SetProperty(o => o.Status, to), token);

                if (affectedRows == 0) return null;
            }
            catch (Exception ex) when ((ex as PostgresException ?? ex.InnerException as PostgresException)?.SqlState
                is PostgresErrorCodes.ExclusionViolation or PostgresErrorCodes.DeadlockDetected)
            {
                // Reopening a closed order whose dates have been booked by somebody else meanwhile.
                throw new ConcurrencyConflictException("The room is already booked for these dates.", ex);
            }

            return await GetById(orderId, token);
        }
    }
}
