using Application.UseCases.Queries.Apartment;

namespace Application.UseCases.Handlers.QueryHandlers.Apartment
{
    public class GetApartmentsQueryHandler(IUnitOfWork unitOfWork) : IQueryHandler<GetApartmentsQuery, PagedResult<ApartmentSummary>>
    {
        public async Task<PagedResult<ApartmentSummary>> Handle(GetApartmentsQuery request, CancellationToken cancellationToken)
        {
            return await unitOfWork.Apartments.GetAll(request.Filter, cancellationToken);
        }
    }
}
