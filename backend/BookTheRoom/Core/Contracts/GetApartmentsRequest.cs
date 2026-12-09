namespace Core.Contracts
{
    public record GetApartmentsRequest
    (
        string? Search,
        string? SortItem,
        string? SortOrder,
        string? Countries,
        decimal? MinPrice,
        decimal? MaxPrice,
        // Comma-separated names of HotelService values. An apartment must offer all of them.
        string? Amenities = null,
        int ItemsCount = 9,
        int Page = 1
    );
}
