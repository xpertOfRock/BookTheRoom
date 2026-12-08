using Core.Contracts;
using Core.Enums;
using Microsoft.EntityFrameworkCore;
using Core.Entities;
using Core.ValueObjects;
using Infrastructure.Data.Repositories;

namespace Tests.IntegrationTests
{
    /// <summary>
    /// Integration tests for <see cref="HotelRepository"/> against a live PostgreSQL
    /// database provided by Testcontainers.
    /// </summary>
    [Collection("Database")]
    public class HotelRepositoryIntegrationTests : IClassFixture<DatabaseFixture>
    {
        private readonly DatabaseFixture _fixture;

        public HotelRepositoryIntegrationTests(DatabaseFixture fixture)
        {
            _fixture = fixture;
        }

        private static Hotel BuildHotel(string nameSuffix = "") => new Hotel
        {
            Name = $"Grand Hotel {nameSuffix}{Guid.NewGuid():N}",
            Description = "Integration test hotel",
            Rating = 4,
            Address = new Address("Ukraine", "Lviv Oblast", "Lviv", "Svobody Ave 1", "79000"),
            Images = new List<string> { "https://example.com/img1.jpg" },
            Comments = new List<Comment>()
        };

        [Fact]
        public async Task Add_WithValidHotel_PersistsToDatabase()
        {
            await using var ctx = _fixture.CreateContext();
            var repo = new HotelRepository(ctx);

            var hotel = BuildHotel();
            var result = await repo.Add(hotel, CancellationToken.None);
            await ctx.SaveChangesAsync();

            Assert.True(result.IsSuccess);
            Assert.True(hotel.Id > 0);

            await using var verify = _fixture.CreateContext();
            var saved = await verify.Hotels.FindAsync(hotel.Id);
            Assert.NotNull(saved);
            Assert.Equal(hotel.Name, saved!.Name);
        }

        [Fact]
        public async Task Add_DuplicateNameAndAddress_ReturnsFail()
        {
            await using var ctx1 = _fixture.CreateContext();
            var repo1 = new HotelRepository(ctx1);

            var hotel = BuildHotel("Dup");
            await repo1.Add(hotel, CancellationToken.None);
            await ctx1.SaveChangesAsync();

            // Try to add the same hotel again with the same name+address.
            await using var ctx2 = _fixture.CreateContext();
            var repo2 = new HotelRepository(ctx2);

            var duplicate = new Hotel
            {
                Name = hotel.Name,
                Description = "duplicate",
                Rating = 3,
                Address = hotel.Address,
                Images = new List<string>(),
                Comments = new List<Comment>()
            };

            var result = await repo2.Add(duplicate, CancellationToken.None);

            Assert.False(result.IsSuccess);
        }

        [Fact]
        public async Task GetById_ExistingHotel_ReturnsCorrectEntity()
        {
            await using var seedCtx = _fixture.CreateContext();
            var hotel = BuildHotel();
            seedCtx.Hotels.Add(hotel);
            await seedCtx.SaveChangesAsync();

            await using var ctx = _fixture.CreateContext();
            var repo = new HotelRepository(ctx);

            var fetched = await repo.GetById(hotel.Id, CancellationToken.None);

            Assert.NotNull(fetched);
            Assert.Equal(hotel.Name, fetched!.Name);
            Assert.Equal("Lviv", fetched.Address.City);
        }

        [Fact]
        public async Task Delete_ExistingHotel_RemovesFromDatabase()
        {
            await using var seedCtx = _fixture.CreateContext();
            var hotel = BuildHotel();
            seedCtx.Hotels.Add(hotel);
            await seedCtx.SaveChangesAsync();

            await using var ctx = _fixture.CreateContext();
            var repo = new HotelRepository(ctx);

            var result = await repo.Delete(hotel.Id, CancellationToken.None);

            Assert.True(result.IsSuccess);

            await using var verify = _fixture.CreateContext();
            var deleted = await verify.Hotels.FindAsync(hotel.Id);
            Assert.Null(deleted);
        }

        [Fact]
        public async Task Update_ExistingHotel_ChangesNameAndRating()
        {
            await using var seedCtx = _fixture.CreateContext();
            var hotel = BuildHotel();
            seedCtx.Hotels.Add(hotel);
            await seedCtx.SaveChangesAsync();

            await using var ctx = _fixture.CreateContext();
            var repo = new HotelRepository(ctx);

            var request = new UpdateHotelRequest(
                Name: "Updated Name",
                Description: "Updated Desc",
                Rating: 5,
                Services: [],
                Address: hotel.Address,
                Images: null);

            var result = await repo.Update(hotel.Id, request, CancellationToken.None);

            Assert.True(result.IsSuccess);

            await using var verify = _fixture.CreateContext();
            var updated = await verify.Hotels.FindAsync(hotel.Id);
            Assert.Equal("Updated Name", updated!.Name);
            Assert.Equal(5, updated.Rating);
        }

        [Fact]
        public async Task GetAll_WithCountryFilter_ReturnsOnlyMatchingHotels()
        {
            await using var seedCtx = _fixture.CreateContext();

            var ukraineHotel = BuildHotel("UA");
            var polandHotel = new Hotel
            {
                Name = $"Poland Hotel {Guid.NewGuid():N}",
                Description = "desc",
                Rating = 3,
                Address = new Address("Poland", "Mazovia", "Warsaw", "Main St 1", "00-001"),
                Images = new List<string>(),
                Comments = new List<Comment>()
            };

            seedCtx.Hotels.AddRange(ukraineHotel, polandHotel);
            await seedCtx.SaveChangesAsync();

            await using var ctx = _fixture.CreateContext();
            var repo = new HotelRepository(ctx);

            var request = new GetHotelsRequest(
                Search: null, SortItem: null, SortOrder: null,
                Countries: "Ukraine", Ratings: null,
                Services: null, UserScore: null);

            var hotels = await repo.GetAll(request, CancellationToken.None);

            Assert.NotEmpty(hotels.Items);
            Assert.All(hotels.Items, h => Assert.Equal("Ukraine", h.Address.Country));
        }

        private static Hotel HotelIn(string marker, string country, int rating, params HotelService[] services) => new()
        {
            Name = $"{marker} {Guid.NewGuid():N}",
            Description = "desc",
            Rating = rating,
            Address = new Address(country, "State", "City", "Main St 1", "00001"),
            Images = ["https://example.com/first.jpg", "https://example.com/second.jpg"],
            Comments = [],
            Services = services.Select(t => new Service { Type = t, Price = t == HotelService.PetsAllowed ? 15 : 0 }).ToList()
        };

        private async Task<PagedResult<HotelSummary>> Find(string marker, string? services = null, int page = 1, int size = 9, string? sort = null)
        {
            await using var ctx = _fixture.CreateContext();
            return await new HotelRepository(ctx).GetAll(new GetHotelsRequest(marker, sort, null, null, null, services, null, size, page));
        }

        [Fact]
        public async Task GetAll_ReturnsOnePage_AndTheNumberOfAllMatchingHotels()
        {
            var marker = $"Paged{Guid.NewGuid():N}"[..20];
            await using (var seed = _fixture.CreateContext())
            {
                seed.Hotels.AddRange(Enumerable.Range(1, 5).Select(i => HotelIn(marker, "Spain", i)));
                await seed.SaveChangesAsync();
            }

            var second = await Find(marker, page: 2, size: 2, sort: "rating");

            Assert.Equal(5, second.TotalCount);
            Assert.Equal(3, second.TotalPages);
            Assert.Equal([3, 4], second.Items.Select(h => h.Rating));
            Assert.Equal("https://example.com/first.jpg", second.Items[0].Preview);
            Assert.Empty((await Find(marker, page: 4, size: 2)).Items);
        }

        [Fact]
        public async Task GetAll_ReturnsOnlyHotelsThatOfferAllChosenServices()
        {
            var marker = $"Svc{Guid.NewGuid():N}"[..20];
            await using (var seed = _fixture.CreateContext())
            {
                seed.Hotels.AddRange(
                    HotelIn(marker + " both", "Italy", 4, HotelService.Pool, HotelService.PetsAllowed),
                    HotelIn(marker + " pool", "Italy", 4, HotelService.Pool),
                    HotelIn(marker + " none", "Italy", 4));
                await seed.SaveChangesAsync();
            }

            var both = await Find(marker, "Pool,petsallowed");
            var pool = await Find(marker, "Pool, unknown");

            Assert.Equal(marker + " both", Assert.Single(both.Items).Name[..(marker.Length + 5)]);
            Assert.Equal([HotelService.Pool, HotelService.PetsAllowed], both.Items[0].Services);
            Assert.Equal(2, pool.TotalCount);
            Assert.Equal(3, (await Find(marker)).TotalCount);
        }

        [Fact]
        public async Task GetAll_SearchIgnoresCase_AndTreatsWildcardsAsText()
        {
            var marker = $"Case{Guid.NewGuid():N}"[..20];
            await using (var seed = _fixture.CreateContext())
            {
                seed.Hotels.Add(HotelIn(marker, "Norway", 3));
                await seed.SaveChangesAsync();
            }

            Assert.Equal(1, (await Find(marker.ToUpperInvariant())).TotalCount);
            Assert.Equal(0, (await Find(marker[..4] + "%" + marker[5..])).TotalCount);
        }

        [Fact]
        public async Task GetCountries_ReturnsEachCountryOnce_InAlphabeticalOrder()
        {
            await using (var seed = _fixture.CreateContext())
            {
                seed.Hotels.AddRange(HotelIn("C", "Zambia", 3), HotelIn("C", "Zambia", 4), HotelIn("C", "Albania", 3));
                await seed.SaveChangesAsync();
            }

            await using var ctx = _fixture.CreateContext();
            var countries = await new HotelRepository(ctx).GetCountries();

            Assert.Equal(countries.Order(StringComparer.Ordinal), countries);
            Assert.Equal(countries.Distinct(), countries);
            Assert.Contains("Zambia", countries);
            Assert.Contains("Albania", countries);
        }

        [Fact]
        public async Task Update_ReplacesTheServices()
        {
            var hotel = HotelIn("Upd", "Greece", 4, HotelService.Pool, HotelService.Minibar);
            await using (var seed = _fixture.CreateContext())
            {
                seed.Hotels.Add(hotel);
                await seed.SaveChangesAsync();
            }

            await using (var ctx = _fixture.CreateContext())
            {
                var request = new UpdateHotelRequest(hotel.Name, hotel.Description, 4,
                    [new HotelServiceItem(HotelService.Breakfast), new HotelServiceItem(HotelService.PetsAllowed, 20, " Small pets ")],
                    hotel.Address, null);
                Assert.True((await new HotelRepository(ctx).Update(hotel.Id, request)).IsSuccess);
                await ctx.SaveChangesAsync();
            }

            await using var verify = _fixture.CreateContext();
            var services = await verify.Services.Where(s => s.HotelId == hotel.Id).OrderBy(s => s.Type).ToListAsync();
            Assert.Equal([HotelService.Breakfast, HotelService.PetsAllowed], services.Select(s => s.Type));
            Assert.Equal((20m, "Small pets"), (services[1].Price, services[1].Description));
        }
    }
}
