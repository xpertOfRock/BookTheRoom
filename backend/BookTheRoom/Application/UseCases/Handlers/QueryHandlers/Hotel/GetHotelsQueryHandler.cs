using Application.Caching;
using Application.UseCases.Queries.Hotel;

namespace Application.UseCases.Handlers.QueryHandlers.Hotel
{
    public class GetHotelsQueryHandler(IUnitOfWork unitOfWork, ICacheService cache) : IQueryHandler<GetHotelsQuery, HotelsPage>
    {
        public async Task<HotelsPage> Handle(GetHotelsQuery request, CancellationToken cancellationToken)
        {
            var hotels = await unitOfWork.Hotels.GetAll(request.Filter, cancellationToken);

            // Changes only when a hotel is created, moved to another country or deleted; those handlers remove the key.
            var countries = await cache.GetAsync<List<string>>(CacheKeys.HotelCountries, cancellationToken);
            if (countries is null)
            {
                countries = await unitOfWork.Hotels.GetCountries(cancellationToken);
                await cache.SetAsync(CacheKeys.HotelCountries, countries, cancellationToken);
            }

            return new HotelsPage(hotels, countries);
        }
    }
}
