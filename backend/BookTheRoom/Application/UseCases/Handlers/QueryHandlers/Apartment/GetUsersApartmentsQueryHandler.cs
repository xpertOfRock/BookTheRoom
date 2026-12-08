using Application.UseCases.Queries.Apartment;

namespace Application.UseCases.Handlers.QueryHandlers.Apartment
{
    public class GetUsersApartmentsQueryHandler(IUnitOfWork unitOfWork) : IQueryHandler<GetUsersApartmentsQuery, PagedResult<ApartmentSummary>>
    {
        public async Task<PagedResult<ApartmentSummary>> Handle(GetUsersApartmentsQuery request, CancellationToken cancellationToken)
        {
            return await unitOfWork.Apartments.GetAllUsersApartments(request.UserId, request.Filter, cancellationToken);
        }
    }
}
