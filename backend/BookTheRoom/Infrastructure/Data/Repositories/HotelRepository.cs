namespace Infrastructure.Data.Repositories
{
    // Data access only. Caching and image storage are handled by the use-case handlers.
    public class HotelRepository(ApplicationDbContext context) : IHotelRepository
    {
        public async Task<IResult> Add(Hotel hotel, CancellationToken token = default)
        {
            var exists = await context.Hotels
                .AnyAsync(h => h.Name == hotel.Name, token);

            if (exists)
            {
                return new Fail("A hotel with this name already exists.");
            }

            await context.Hotels.AddAsync(hotel, token);

            return new Success("Entity 'Hotel' was created successfully.");
        }

        public async Task<IResult> Delete(int id, CancellationToken token = default)
        {
            var rowsAffected = await context.Hotels
                .Where(h => h.Id == id)
                .ExecuteDeleteAsync(token);

            if (rowsAffected == 0) throw new EntityNotFoundException<Hotel>();

            return new Success("Entity 'Hotel' was deleted successfully.");
        }

        public async Task<PagedResult<HotelSummary>> GetAll(GetHotelsRequest request, CancellationToken token = default)
        {
            var query = context.Hotels.AsNoTracking();

            if (RepositoryHelpers.ContainsPattern(request.Search) is string pattern)
            {
                query = query.Where(h =>
                    EF.Functions.ILike(h.Name, pattern, RepositoryHelpers.LikeEscape) ||
                    EF.Functions.ILike(h.Address.Country, pattern, RepositoryHelpers.LikeEscape) ||
                    EF.Functions.ILike(h.Address.State, pattern, RepositoryHelpers.LikeEscape) ||
                    EF.Functions.ILike(h.Address.City, pattern, RepositoryHelpers.LikeEscape));
            }

            if (request.UserScore is not null)
            {
                // Average over an empty set is NULL in SQL, so hotels without scores are filtered out.
                query = query.Where(h =>
                    h.Comments!
                        .Where(c => c.UserScore > 0)
                        .Average(c => c.UserScore) >= request.UserScore);
            }

            var countries = RepositoryHelpers.SplitList(request.Countries);
            if (countries.Count > 0)
            {
                query = query.Where(h => countries.Contains(h.Address.Country));
            }

            var ratings = RepositoryHelpers.ParseInts(request.Ratings);
            if (ratings.Count > 0)
            {
                query = query.Where(h => ratings.Contains(h.Rating));
            }

            // A guest who ticks "pool" and "pets" needs both, so every chosen service must be offered.
            foreach (var service in RepositoryHelpers.ParseEnums<HotelService>(request.Services))
            {
                query = query.Where(h => h.Services!.Any(s => s.Type == service));
            }

            Expression<Func<Hotel, object>> sortKey = request.SortItem?.ToLower() switch
            {
                "name" => h => h.Name,
                "rating" => h => h.Rating,
                "score" => h => h.Comments!.Where(c => c.UserScore > 0).Average(c => c.UserScore) ?? 0,
                _ => h => h.Id
            };

            // Id as the second key keeps the order stable, so a hotel never appears on two pages.
            var sorted = query.SortBy(sortKey, request.SortOrder).ThenBy(h => h.Id);

            // Only the columns the catalogue shows: the comments are reduced to their average in SQL.
            // Images are one text column (see HotelConfiguration), so the first one is taken after reading.
            var page = await sorted
                .Select(h => new
                {
                    h.Id,
                    h.Name,
                    h.Images,
                    h.Rating,
                    h.Address,
                    Score = h.Comments!.Where(c => c.UserScore > 0).Average(c => (double?)c.UserScore),
                    Services = h.Services!.Select(s => s.Type).ToList()
                })
                .ToPagedResultAsync(request.Page, request.ItemsCount, token);

            var hotels = page.Items
                .Select(h => new HotelSummary(h.Id, h.Name, h.Images?.FirstOrDefault(), h.Rating, h.Address, h.Score, h.Services.Order().ToList()))
                .ToList();

            return new PagedResult<HotelSummary>(hotels, page.TotalCount, page.Page, page.PageSize);
        }

        public async Task<List<string>> GetCountries(CancellationToken token = default)
        {
            return await context.Hotels
                .AsNoTracking()
                .Select(h => h.Address.Country)
                .Distinct()
                .OrderBy(country => country)
                .ToListAsync(token);
        }

        public async Task<Hotel?> GetById(int id, CancellationToken token = default)
        {
            var hotel = await context.Hotels
                .Include(h => h.Address)
                .Include(h => h.Rooms)
                .Include(h => h.Comments)
                .Include(h => h.Services)
                .AsSplitQuery()
                .AsNoTracking()
                .FirstOrDefaultAsync(h => h.Id == id, token);

            if (hotel is null) throw new EntityNotFoundException<Hotel>();

            return hotel;
        }

        public async Task<IResult> Update(int id, UpdateHotelRequest request, CancellationToken token = default)
        {
            int affectedRows;

            if (request.Images is not null && request.Images.Count > 0)
            {
                affectedRows = await context.Hotels
                        .Where(h => h.Id == id)
                        .ExecuteUpdateAsync(e => e
                        .SetProperty(h => h.Images, request.Images),
                        token);

                if (affectedRows == 0) return new Fail("Entity 'Hotel' was not found.", ErrorStatuses.NotFoundError);
            }

            affectedRows = await context.Hotels
                .Where(h => h.Id == id)
                .ExecuteUpdateAsync(e => e
                .SetProperty(h => h.Name, request.Name)
                .SetProperty(h => h.Description, request.Description)
                .SetProperty(h => h.Rating, request.Rating)
                .SetProperty(h => h.Address.Country, request.Address.Country)
                .SetProperty(h => h.Address.State, request.Address.State)
                .SetProperty(h => h.Address.City, request.Address.City)
                .SetProperty(h => h.Address.Street, request.Address.Street)
                .SetProperty(h => h.Address.PostalCode, request.Address.PostalCode)
                .SetProperty(h => h.Latitude, request.Latitude)
                .SetProperty(h => h.Longitude, request.Longitude),
                token);

            if (affectedRows == 0) return new Fail("Entity 'Hotel' was not found.", ErrorStatuses.NotFoundError);

            // The form always sends the full list, so the old one is replaced. Runs in the caller's transaction.
            await context.Services.Where(s => s.HotelId == id).ExecuteDeleteAsync(token);
            await context.Services.AddRangeAsync(HotelServiceItem.ToEntities(id, request.Services), token);

            return new Success("Entity 'Hotel' was updated successfully.");
        }
    }
}
