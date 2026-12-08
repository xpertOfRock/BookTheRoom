namespace Core.Contracts
{
    /// <summary>One page of a list and the size of the whole list, so that the client can draw the pagination.</summary>
    public record PagedResult<T>(IReadOnlyList<T> Items, int TotalCount, int Page, int PageSize)
    {
        public int TotalPages => PageSize > 0 ? (TotalCount + PageSize - 1) / PageSize : 0;
    }
}
