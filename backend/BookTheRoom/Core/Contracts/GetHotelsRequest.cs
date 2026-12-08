namespace Core.Contracts
{
    public record GetHotelsRequest
    (
        string? Search,
        string? SortItem,
        string? SortOrder,
        // Comma-separated lists, as they come from the query string.
        string? Countries,
        string? Ratings,
        // Names of HotelService values. A hotel must offer all of them.
        string? Services,
        float? UserScore,
        int ItemsCount = 9,
        int Page = 1
    );
}
