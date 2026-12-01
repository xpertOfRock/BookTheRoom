using Application.Caching;
using Application.UseCases.Queries.Hotel;

namespace Application.UseCases.Handlers.QueryHandlers.Hotel
{
    public class GetHotelQueryHandler(IUnitOfWork unitOfWork, ICacheService cache) : IQueryHandler<GetHotelQuery, Core.Entities.Hotel>
    {
        public async Task<Core.Entities.Hotel> Handle(GetHotelQuery request, CancellationToken cancellationToken)
        {
            var key = CacheKeys.Hotel(request.Id);

            var cached = await cache.GetAsync<Core.Entities.Hotel>(key, cancellationToken);

            if (cached is not null) return cached;

            // Repository throws EntityNotFoundException when the hotel does not exist.
            var hotel = (await unitOfWork.Hotels.GetById(request.Id, cancellationToken))!;

            await cache.SetAsync(key, hotel, cancellationToken);

            return hotel;
        }
    }
}
