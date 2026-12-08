using Api.DTOs;

namespace Api.Contracts.Hotel
{
    public record GetHotelsResponse(
        List<HotelsDTO> Hotels,
        int Page,
        int PageSize,
        int TotalCount,
        int TotalPages,
        // All countries that have hotels, for the country filter.
        IReadOnlyList<string> Countries);
}
