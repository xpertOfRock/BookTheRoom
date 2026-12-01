using Application.Caching;
using Application.UseCases.Queries.Apartment;

namespace Application.UseCases.Handlers.QueryHandlers.Apartment
{
    internal class GetApartmentQueryHandler(IUnitOfWork unitOfWork, ICacheService cache) : IQueryHandler<GetApartmentQuery, Core.Entities.Apartment>
    {
        public async Task<Core.Entities.Apartment> Handle(GetApartmentQuery request, CancellationToken cancellationToken)
        {
            var key = CacheKeys.Apartment(request.Id);

            var cached = await cache.GetAsync<Core.Entities.Apartment>(key, cancellationToken);

            if (cached is not null) return cached;

            var apartment = await unitOfWork.Apartments.GetById(request.Id, cancellationToken);

            await cache.SetAsync(key, apartment, cancellationToken);

            return apartment;
        }
    }
}
