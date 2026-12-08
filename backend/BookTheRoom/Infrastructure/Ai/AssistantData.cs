using Application.Assistant;

namespace Infrastructure.Ai
{
    public class AssistantData(ApplicationDbContext context) : IAssistantData
    {
        // The same as in CreateOrderCommandHandler: the guest must see the price that will be charged.
        private const decimal ServiceFee = 1.05m;
        private const int RoomsPerHotel = 2;
        private const int MaxBookings = 10;
        private const int ShortDescription = 200;

        public async Task<(List<RoomOffer> Rooms, int Total)> SearchAsync(RoomSearch search, int limit, CancellationToken token = default)
        {
            var query = FreeRooms(search.CheckIn, search.CheckOut);

            if (search.Place is not null)
            {
                // % and _ typed by the guest must not work as wildcards.
                var pattern = $"%{search.Place.Replace("\\", "\\\\").Replace("%", "\\%").Replace("_", "\\_")}%";
                query = query.Where(x => EF.Functions.ILike(x.Hotel.Address.Country, pattern, "\\") || EF.Functions.ILike(x.Hotel.Address.State, pattern, "\\") ||
                                         EF.Functions.ILike(x.Hotel.Address.City, pattern, "\\") || EF.Functions.ILike(x.Hotel.Name, pattern, "\\"));
            }

            if (search.MaxPricePerNight is decimal max) query = query.Where(x => x.Room.Price * ServiceFee <= max);
            if (search.MinStars is int stars) query = query.Where(x => x.Hotel.Rating >= stars);
            if (search.Category is RoomCategory category) query = query.Where(x => x.Room.Category == category);
            foreach (var service in search.Services) query = query.Where(x => x.Hotel.Services!.Any(s => s.Type == service));

            var offers = (await query.ToListAsync(token)).Select(x => ToOffer(x, search.CheckIn, search.CheckOut)).ToList();

            var rooms = offers.GroupBy(o => o.HotelId)
                // Different kinds of rooms of one hotel are more useful than two equal ones.
                .SelectMany(hotel => hotel.OrderBy(o => o.PricePerNight).DistinctBy(o => o.RoomName).Take(RoomsPerHotel))
                .OrderByDescending(o => search.CheapestFirst ? 0 : o.GuestScore ?? 0)
                .ThenByDescending(o => search.CheapestFirst ? 0 : o.Stars)
                .ThenBy(o => o.PricePerNight)
                .Take(limit).ToList();

            return (rooms, offers.Count);
        }

        public async Task<RoomOffer?> GetFreeRoomAsync(int hotelId, int roomNumber, DateOnly checkIn, DateOnly checkOut, CancellationToken token = default)
        {
            var room = await FreeRooms(checkIn, checkOut).FirstOrDefaultAsync(x => x.Room.HotelId == hotelId && x.Room.Number == roomNumber, token);
            return room is null ? null : ToOffer(room, checkIn, checkOut);
        }

        public async Task<HotelInfo?> GetHotelAsync(int hotelId, CancellationToken token = default)
        {
            var hotel = await context.Hotels.AsNoTracking().Where(h => h.Id == hotelId).Select(h => new
            {
                h.Id, h.Name, h.Address, h.Rating, h.Description,
                Services = h.Services!.OrderBy(s => s.Type).Select(s => new ServiceInfo(s.Type.ToString(), s.Price, s.Description)).ToList(),
                Score = h.Comments!.Where(c => c.UserScore > 0).Average(c => (double?)c.UserScore),
                Reviews = h.Comments!.Count,
                Rooms = h.Rooms!.Count,
                Min = h.Rooms!.Min(r => (decimal?)r.Price),
                Max = h.Rooms!.Max(r => (decimal?)r.Price)
            }).FirstOrDefaultAsync(token);

            return hotel is null ? null : new HotelInfo(hotel.Id, hotel.Name, hotel.Address.ToString(), hotel.Rating, Round(hotel.Score), hotel.Reviews,
                hotel.Services, hotel.Description, hotel.Rooms, Money(hotel.Min * ServiceFee), Money(hotel.Max * ServiceFee));
        }

        public async Task<List<GuestBooking>> GetBookingsAsync(string userId, CancellationToken token = default)
        {
            var orders = await (
                from order in context.Orders
                join hotel in context.Hotels on order.HotelId equals hotel.Id
                where order.UserId == userId
                orderby order.CheckIn descending
                select new { Order = order, hotel.Name }).AsNoTracking().Take(MaxBookings).ToListAsync(token);

            return orders.Select(x => new GuestBooking(x.Order.Id, x.Name, x.Order.RoomNumber, Day(x.Order.CheckIn), Day(x.Order.CheckOut),
                Math.Round(x.Order.OverallPrice, 2), x.Order.Status)).ToList();
        }

        private sealed class FreeRoom
        {
            public required Room Room { get; init; }
            public required Hotel Hotel { get; init; }
            public double? Score { get; init; }
            public required List<HotelService> Services { get; init; }
        }

        private IQueryable<FreeRoom> FreeRooms(DateOnly checkIn, DateOnly checkOut)
        {
            var (start, end) = (Midnight(checkIn), Midnight(checkOut));

            return from room in context.Rooms.AsNoTracking()
                   join hotel in context.Hotels.AsNoTracking() on room.HotelId equals hotel.Id
                   where !context.Orders.Any(o => o.HotelId == room.HotelId && o.RoomNumber == room.Number &&
                       OrderStatuses.HoldingRoom.Contains(o.Status) && o.CheckIn < end && o.CheckOut > start)
                   select new FreeRoom
                   {
                       Room = room,
                       Hotel = hotel,
                       Services = hotel.Services!.Select(s => s.Type).ToList(),
                       Score = context.Comments.Where(c => c.HotelId == hotel.Id && c.UserScore > 0).Average(c => (double?)c.UserScore)
                   };
        }

        private static RoomOffer ToOffer(FreeRoom x, DateOnly checkIn, DateOnly checkOut)
        {
            var nights = checkOut.DayNumber - checkIn.DayNumber;

            return new RoomOffer(x.Hotel.Id, x.Hotel.Name, x.Hotel.Address.Country, x.Hotel.Address.City, x.Hotel.Rating, Round(x.Score), x.Services.Order().Select(s => s.ToString()).ToList(),
                x.Room.Number, x.Room.Name, x.Room.Category, Math.Round(x.Room.Price * ServiceFee, 2), nights, Math.Round(x.Room.Price * ServiceFee * nights, 2),
                x.Room.Images?.Find(i => i.Length > 0),
                x.Hotel.Description.Length <= ShortDescription ? x.Hotel.Description : x.Hotel.Description[..ShortDescription] + "...");
        }

        private static DateTimeOffset Midnight(DateOnly day) => new(day.ToDateTime(TimeOnly.MinValue), TimeSpan.Zero);
        private static DateOnly Day(DateTimeOffset moment) => DateOnly.FromDateTime(moment.UtcDateTime);
        private static double? Round(double? score) => score is double s ? Math.Round(s, 1) : null;
        private static decimal? Money(decimal? value) => value is decimal v ? Math.Round(v, 2) : null;
    }
}
