namespace Application.Interfaces
{
    public interface IHotelRepository
    {
        /// <summary>One page of the catalogue for the given filters and the number of all matching hotels.</summary>
        Task<PagedResult<HotelSummary>> GetAll(GetHotelsRequest request, CancellationToken token = default);

        /// <summary>Countries that have at least one hotel, in alphabetical order.</summary>
        Task<List<string>> GetCountries(CancellationToken token = default);

        Task<Hotel?> GetById(int id, CancellationToken token = default);
        Task<IResult> Add(Hotel hotel, CancellationToken token = default);
        Task<IResult> Update(int id, UpdateHotelRequest request, CancellationToken token = default);
        Task<IResult> Delete(int id, CancellationToken token = default);
    }
}
