
namespace Infrastructure.Data.Repositories
{
    // Data access only. Caching and image storage are handled by the use-case handlers.
    public class RoomRepository(ApplicationDbContext context) : IRoomRepository
    {
        public async Task<IResult> Add(Room room, CancellationToken token = default)
        {
            var existingRoom = await context.Rooms
                .AsNoTracking()
                .FirstOrDefaultAsync(r => r.HotelId == room.HotelId && r.Number == room.Number, token);

            if (existingRoom is not null)
            {
                return new Fail("Entity with this hotelId and number already exists.");
            }
            await context.Rooms.AddAsync(room, token);

            return new Success("Entity 'Room' was created successfully.");
        }

        public async Task<IResult> Delete(int hotelId, int number, CancellationToken token = default)
        {
            var affectedRows = await context.Rooms
                .Where(x => x.HotelId == hotelId && x.Number == number)
                .ExecuteDeleteAsync(token);

            if(affectedRows == 0) throw new EntityNotFoundException<Room>();

            return new Success("Entity 'Room' was deleted successfully.");
        }
        public async Task<List<Room>> GetAllRooms(CancellationToken token = default)
        {
            return await context.Rooms
                .AsNoTracking()
                .ToListAsync(token);
        }
        public async Task<List<Room>> GetAll(int hotelId, GetRoomsRequest request, CancellationToken token = default)
        {
            var query = context.Rooms
                .Where(r => r.HotelId == hotelId)
                .AsNoTracking();

            if (RepositoryHelpers.ContainsPattern(request.Search) is string pattern)
            {
                query = query.Where(r =>
                    EF.Functions.ILike(r.Name, pattern, RepositoryHelpers.LikeEscape) ||
                    EF.Functions.ILike(r.Description, pattern, RepositoryHelpers.LikeEscape));
            }

            // Categories come as numbers of RoomCategory.
            var categories = RepositoryHelpers.ParseInts(request.Categories);
            if (categories.Count > 0)
            {
                query = query.Where(r => categories.Contains((int)r.Category));
            }

            if (request.MinPrice is not null && request.MinPrice >= 0)
            {
                query = query.Where(r => r.Price >= request.MinPrice);
            }

            if (request.MaxPrice is not null && request.MaxPrice >= 1m)
            {
                query = query.Where(r => r.Price <= request.MaxPrice);
            }

            Expression<Func<Room, object>> selectorKey = request.SortItem?.ToLower() switch
            {
                "price" => room => room.Price,
                "category" => room => (int)room.Category,
                "number" => room => room.Number,
                _ => room => room.Name
            };

            return await query
                .SortBy(selectorKey, request.SortOrder)
                .ThenBy(r => r.Number)
                .ToListAsync(token);
        }

        public async Task<Room?> GetById(int hotelId, int number, CancellationToken token = default)
        {
            var room = await context.Rooms
                .AsNoTracking()
                .FirstOrDefaultAsync(
                    r => r.HotelId == hotelId &&
                    r.Number == number, token);

            if (room is null) throw new EntityNotFoundException<Room>();

            return room;
        }

        public async Task<IResult> Update(int hotelId, int number, UpdateRoomRequest request, CancellationToken token = default)
        {
            if (request.Images is not null && request.Images.Count > 0)
            {
                await context.Rooms
                        .Where(h => h.HotelId == hotelId && h.Number == number)
                        .ExecuteUpdateAsync(e => e
                        .SetProperty(h => h.Images, request.Images),
                        token);
            }

            var affectedRows = await context.Rooms
                .Where(r => r.HotelId == hotelId && r.Number == number)
                .ExecuteUpdateAsync(e => e
                .SetProperty(r => r.Name, request.Name)
                .SetProperty(r => r.Description, request.Description)
                .SetProperty(r => r.Price, request.Price)
                .SetProperty(r => r.Category, request.Category),
                token);

            if(affectedRows == 0) throw new EntityNotFoundException<Room>();

            return new Success("Entity 'Room' was updated successfully.");
        }
    }
}
