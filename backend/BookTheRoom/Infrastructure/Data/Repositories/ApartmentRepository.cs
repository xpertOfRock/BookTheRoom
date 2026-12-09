namespace Infrastructure.Data.Repositories
{
    // Data access only. Caching and image storage are handled by the use-case handlers.
    public class ApartmentRepository(ApplicationDbContext context) : IApartmentRepository
    {
        public async Task<IResult> Add(Apartment apartment, CancellationToken token = default)
        {

            var existingApartment = await context.Apartments
                .AsNoTracking()
                .Include(a => a.Address)
                .FirstOrDefaultAsync(a => a.Address.Country == apartment.Address.Country &&
                                          a.Address.State == apartment.Address.State &&
                                          a.Address.City == apartment.Address.City &&
                                          a.Address.Street == apartment.Address.Street &&
                                          a.Address.PostalCode == apartment.Address.PostalCode, token);

            if (existingApartment is not null)
            {
                return new Fail("Entity with this address already exists.");
            }

            await context.Apartments.AddAsync(apartment, token);

            return new Success("New entity 'Apartment' created successfully.");
        }

        public async Task<IResult> Delete(int id, string userId, CancellationToken token = default)
        {
            var ownerId = await context.Apartments
                .Where(a => a.Id == id)
                .Select(a => a.OwnerId)
                .FirstOrDefaultAsync(token);

            if (ownerId is null)
            {
                return new Fail("Impossible to delete a non-existent entity.", ErrorStatuses.NotFoundError);
            }

            if (ownerId != userId)
            {
                return new Fail("Mismatch between OwnerId property and passed value.");
            }

            var rowsAffected = await context.Apartments
                .Where(x => x.Id == id)
                .ExecuteDeleteAsync(token);

            if (rowsAffected == 0) throw new EntityNotFoundException<Apartment>();

            return new Success("Entity 'Apartment' was deleted successfully.");
        }
        public async Task<PagedResult<ApartmentSummary>> GetAllUsersApartments(string userId, GetApartmentsRequest request, CancellationToken token = default)
        {
            var query = context.Apartments
                .AsNoTracking()
                .Where(a => a.OwnerId == userId);

            if (RepositoryHelpers.ContainsPattern(request.Search) is string pattern)
            {
                query = query.Where(a =>
                    EF.Functions.ILike(a.Title, pattern, RepositoryHelpers.LikeEscape) ||
                    EF.Functions.ILike(a.Address.Country, pattern, RepositoryHelpers.LikeEscape) ||
                    EF.Functions.ILike(a.Address.State, pattern, RepositoryHelpers.LikeEscape) ||
                    EF.Functions.ILike(a.Address.City, pattern, RepositoryHelpers.LikeEscape));
            }

            return await ToPage(query, request, token);
        }

        public async Task<PagedResult<ApartmentSummary>> GetAll(GetApartmentsRequest request, CancellationToken token = default)
        {
            var query = context.Apartments.AsNoTracking();

            // Unlike the owner's list, the public one is not searched by title.
            if (RepositoryHelpers.ContainsPattern(request.Search) is string pattern)
            {
                query = query.Where(a =>
                    EF.Functions.ILike(a.Address.Country, pattern, RepositoryHelpers.LikeEscape) ||
                    EF.Functions.ILike(a.Address.State, pattern, RepositoryHelpers.LikeEscape) ||
                    EF.Functions.ILike(a.Address.City, pattern, RepositoryHelpers.LikeEscape));
            }

            return await ToPage(query, request, token);
        }

        /// <summary>Filters, sorts and reads one page; the comments are reduced to their average in SQL.</summary>
        private static async Task<PagedResult<ApartmentSummary>> ToPage(
            IQueryable<Apartment> query, GetApartmentsRequest request, CancellationToken token)
        {
            var countries = RepositoryHelpers.SplitList(request.Countries);
            if (countries.Count > 0)
            {
                query = query.Where(a => countries.Contains(a.Address.Country));
            }

            if (request.MinPrice is not null && request.MinPrice >= 0)
            {
                query = query.Where(x => x.PriceForNight >= request.MinPrice);
            }

            if (request.MaxPrice is not null && request.MaxPrice >= 1m)
            {
                query = query.Where(x => x.PriceForNight <= request.MaxPrice);
            }

            // Like the hotel filter: a guest who ticks "Wi-Fi" and "pets" needs both.
            foreach (var amenity in RepositoryHelpers.ParseEnums<HotelService>(request.Amenities))
            {
                query = query.Where(a => a.Amenities.Contains(amenity));
            }

            Expression<Func<Apartment, object>> sortKey = request.SortItem?.ToLower() switch
            {
                "title" => apartment => apartment.Title,
                "price" => apartment => apartment.PriceForNight,
                _ => apartment => apartment.Id
            };

            var page = await query
                .SortBy(sortKey, request.SortOrder)
                .ThenBy(a => a.Id)
                .Select(a => new
                {
                    a.Id,
                    a.Title,
                    a.PriceForNight,
                    a.Address,
                    a.CreatedAt,
                    a.Images,
                    a.Amenities,
                    Score = a.Comments!.Where(c => c.UserScore > 0).Average(c => (double?)c.UserScore)
                })
                .ToPagedResultAsync(request.Page, request.ItemsCount, token);

            var apartments = page.Items
                .Select(a => new ApartmentSummary(a.Id, a.Title, a.PriceForNight, a.Address, a.CreatedAt, a.Images?.FirstOrDefault(), a.Score, a.Amenities.Order().ToList()))
                .ToList();

            return new PagedResult<ApartmentSummary>(apartments, page.TotalCount, page.Page, page.PageSize);
        }

        public async Task<Apartment> GetById(int id, CancellationToken token = default)
        {
            var apartment = await context.Apartments
                .Include(h => h.Address)
                .Include(h => h.Comments)
                .Include(h => h.Chats)
                .AsSplitQuery()
                .AsNoTracking()
                .FirstOrDefaultAsync(h => h.Id == id, token);

            if (apartment is null)
            {
                throw new EntityNotFoundException<Apartment>();
            }

            return apartment;
        }

        public async Task<IResult> Update(int id, string userId, UpdateApartmentRequest request, CancellationToken token = default)
        {
            var ownerId = await context.Apartments
                .Where(a => a.Id == id)
                .Select(a => a.OwnerId)
                .FirstOrDefaultAsync(token);

            if (ownerId is null)
            {
                throw new EntityNotFoundException<Apartment>();
            }

            if(ownerId != userId)
            {
                return new Fail("Mismatch between OwnerId property and passed value.");
            }

            int affectedRows;
            var amenities = request.Amenities?.Distinct().ToList() ?? [];

            if (request.Images is not null && request.Images.Count > 0)
            {
                affectedRows = await context.Apartments
                        .Where(a => a.Id == id)
                        .ExecuteUpdateAsync(e => e
                        .SetProperty(a => a.Images, request.Images), token);

                if(affectedRows == 0) return new Fail("Entity 'Apartment' was not found.", ErrorStatuses.NotFoundError);
            }

            affectedRows = await context.Apartments
                .Where(a => a.Id == id)
                .ExecuteUpdateAsync(e => e
                .SetProperty(a => a.Title, request.Title)
                .SetProperty(a => a.Description, request.Description)
                .SetProperty(a => a.PriceForNight, request.Price)
                .SetProperty(a => a.Address.Country, request.Address.Country)
                .SetProperty(a => a.Address.State, request.Address.State)
                .SetProperty(a => a.Address.City, request.Address.City)
                .SetProperty(a => a.Address.Street, request.Address.Street)
                .SetProperty(a => a.Address.PostalCode, request.Address.PostalCode)
                .SetProperty(a => a.Telegram, request.Telegram)
                .SetProperty(a => a.Instagram, request.Instagram)
                .SetProperty(a => a.Amenities, amenities), token);

            return affectedRows == 0
                ? new Fail("Entity 'Apartment' was not found.", ErrorStatuses.NotFoundError)
                : new Success("Entity 'Apartment' was updated successfully.");
        }

        public async Task<List<int>> UpdateUserDataInUserApartments(string userId, UpdateUserDataInUserApartmentsRequest request, CancellationToken token = default)
        {
            var apartmentIds = await context.Apartments
                .AsNoTracking()
                .Where(x => x.OwnerId == userId)
                .Select(x => x.Id)
                .ToListAsync(token);

            if (apartmentIds.Count == 0) return apartmentIds;

            await context.Apartments
                .Where(x => x.OwnerId == userId)
                .ExecuteUpdateAsync(e => e
                .SetProperty(x => x.PhoneNumber, request.PhoneNumber)
                .SetProperty(x => x.Email, request.Email)
                .SetProperty(x => x.OwnerName, request.OwnerName), token);

            return apartmentIds;
        }
    }
}
