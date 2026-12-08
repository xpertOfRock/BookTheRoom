using Application.UseCases.Abstractions;

namespace Application.UseCases.Queries.Hotel
{
    /// <summary>
    /// The catalogue page and the countries for the country filter. The countries don't depend on the filters,
    /// they are returned here only to save the client a second request.
    /// </summary>
    public record HotelsPage(PagedResult<HotelSummary> Hotels, IReadOnlyList<string> Countries);

    public class GetHotelsQuery : IQuery<HotelsPage>
    {
        public GetHotelsRequest Filter { get; set; }
        public GetHotelsQuery(GetHotelsRequest request)
        {
            Filter = request;
        }
    }
}
