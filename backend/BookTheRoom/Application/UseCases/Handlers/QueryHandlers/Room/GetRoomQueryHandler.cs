using Application.Caching;
using Application.UseCases.Queries.Room;

namespace Application.UseCases.Handlers.QueryHandlers.Room
{
    public class GetRoomQueryHandler(IUnitOfWork unitOfWork, ICacheService cache) : IQueryHandler<GetRoomQuery, Core.Entities.Room>
    {
        public async Task<Core.Entities.Room> Handle(GetRoomQuery request, CancellationToken cancellationToken)
        {
            var key = CacheKeys.Room(request.HotelId, request.Number);

            var cached = await cache.GetAsync<Core.Entities.Room>(key, cancellationToken);

            if (cached is not null) return cached;

            // Repository throws EntityNotFoundException when the room does not exist.
            var room = (await unitOfWork.Rooms.GetById(request.HotelId, request.Number, cancellationToken))!;

            await cache.SetAsync(key, room, cancellationToken);

            return room;
        }
    }
}
