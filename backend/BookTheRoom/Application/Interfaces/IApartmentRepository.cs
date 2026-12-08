namespace Application.Interfaces
{
    public interface IApartmentRepository
    {
        Task<PagedResult<ApartmentSummary>> GetAll(GetApartmentsRequest request, CancellationToken token = default);
        Task<PagedResult<ApartmentSummary>> GetAllUsersApartments(string userId, GetApartmentsRequest request, CancellationToken token = default);
        Task<Apartment> GetById(int id, CancellationToken token = default);
        Task<IResult> Add(Apartment apartment, CancellationToken token = default);
        Task<IResult> Update(int id, string userId, UpdateApartmentRequest request, CancellationToken token = default);
        Task<List<int>> UpdateUserDataInUserApartments(string userId, UpdateUserDataInUserApartmentsRequest request, CancellationToken token = default);
        Task<IResult> Delete(int id, string userId, CancellationToken token = default);
    }
}
