using Application.UseCases.Abstractions;

namespace Application.UseCases.Queries.Apartment
{
    public class GetApartmentsQuery : IQuery<PagedResult<ApartmentSummary>>
    {
        public GetApartmentsRequest Filter { get; set; }
        public GetApartmentsQuery(GetApartmentsRequest request)
        {
            Filter = request;
        }
    }
}
