using Application.Messaging;

namespace Infrastructure.Data.Repositories
{
    public class InventoryReader(ApplicationDbContext context) : IInventoryReader
    {
        public async Task<InventorySnapshot> ReadAsync(CancellationToken token = default)
        {
            var rooms = await (
                from room in context.Rooms
                join hotel in context.Hotels on room.HotelId equals hotel.Id
                orderby hotel.Name, room.Number
                select new InventoryRoom(hotel.Id, hotel.Name, hotel.Address.City, room.Number, room.Name, room.Price))
                .ToListAsync(token);

            var now = DateTimeOffset.UtcNow;

            var occupancies = await context.Orders
                .Where(o => OrderStatuses.HoldingRoom.Contains(o.Status) && o.CheckOut > now)
                .Select(o => new InventoryOccupancy(o.Id, o.HotelId, o.RoomNumber, o.CheckIn, o.CheckOut, o.ChannelReservationId))
                .ToListAsync(token);

            return new InventorySnapshot(rooms, occupancies);
        }
    }
}
