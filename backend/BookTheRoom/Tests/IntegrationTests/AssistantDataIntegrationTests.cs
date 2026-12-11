using Application.Assistant;
using Core.Entities;
using Core.Enums;
using Core.ValueObjects;
using Infrastructure.Ai;
using Microsoft.EntityFrameworkCore;

namespace Tests.IntegrationTests
{
    [Collection("Database")]
    public class AssistantDataIntegrationTests(DatabaseFixture fixture) : IClassFixture<DatabaseFixture>, IAsyncLifetime
    {
        private static readonly DateOnly CheckIn = new(2036, 3, 10);
        private static readonly DateOnly CheckOut = new(2036, 3, 12);
        private int _ice;
        private int _palace;

        public async Task InitializeAsync()
        {
            await using var context = fixture.CreateContext();
            await context.Orders.ExecuteDeleteAsync();
            await context.Hotels.ExecuteDeleteAsync();

            Hotel NewHotel(string name, string country, string city, int stars, bool pool) =>
                new() { Name = name, Description = "About " + name, Rating = stars, Images = [],
                       Services = pool ? [new Service { Type = HotelService.Pool }, new Service { Type = HotelService.PetsAllowed, Price = 15 }] : [], Address = new Address(country, city, city, "Street 1", "1") };

            var ice = NewHotel("Ice House", "Sweden", "Kiruna", 4, false);
            var palace = NewHotel("100% Palace", "Turkey", "Istanbul", 5, true);
            context.Hotels.AddRange(ice, palace);
            await context.SaveChangesAsync();
            (_ice, _palace) = (ice.Id, palace.Id);

            Room NewRoom(int hotel, int number, string name, decimal price, RoomCategory category) =>
                new() { HotelId = hotel, Number = number, Name = name, Description = "d", Price = price, Category = category, Images = ["https://img/" + number] };

            context.Rooms.AddRange(
                NewRoom(_ice, 1, "Snow", 100, RoomCategory.OneBedApartments), NewRoom(_ice, 2, "Snow", 100, RoomCategory.OneBedApartments),
                NewRoom(_ice, 3, "Snow Twin", 120, RoomCategory.TwoBedApartments), NewRoom(_ice, 4, "Art Suite", 400, RoomCategory.Luxury),
                NewRoom(_palace, 1, "Deluxe", 200, RoomCategory.OneBedApartments));
            context.Comments.AddRange(
                new Comment { HotelId = _ice, UserId = "u", Username = "u", Description = "c", UserScore = 9, CreatedAt = DateTime.UtcNow },
                new Comment { HotelId = _ice, UserId = "u", Username = "u", Description = "c", UserScore = 8, CreatedAt = DateTime.UtcNow },
                new Comment { HotelId = _ice, UserId = "u", Username = "u", Description = "c", UserScore = null, CreatedAt = DateTime.UtcNow });
            await context.SaveChangesAsync();
        }

        public Task DisposeAsync() => Task.CompletedTask;

        private async Task<(List<RoomOffer> Rooms, int Total)> Search(string? place = null, decimal? max = null, int? stars = null, RoomCategory? category = null, HotelService[]? services = null, bool cheapest = false)
        {
            await using var context = fixture.CreateContext();
            return await new AssistantData(context).SearchAsync(new RoomSearch(CheckIn, CheckOut, place, max, stars, category, services ?? [], cheapest), 12);
        }

        private async Task Book(int hotel, int room, OrderStatus status, string? userId = null)
        {
            await using var context = fixture.CreateContext();
            var from = new DateTimeOffset(CheckIn.ToDateTime(TimeOnly.MinValue), TimeSpan.Zero);
            context.Orders.Add(new Order { HotelId = hotel, RoomNumber = room, FirstName = "a", LastName = "b", Status = status, CheckIn = from, CheckOut = from.AddDays(1), CreatedAt = from, OverallPrice = 105, UserId = userId });
            await context.SaveChangesAsync();
        }

        [Fact]
        public async Task Search_ShowsDifferentRoomsOfEachHotel_BestFirst_WithTheFinalPrice()
        {
            var (rooms, total) = await Search();

            Assert.Equal(5, total);
            Assert.Equal([(_ice, "Snow"), (_ice, "Snow Twin"), (_palace, "Deluxe")], rooms.Select(r => (r.HotelId, r.RoomName)));
            Assert.Equal((105m, 2, 210m, 8.5, 4), (rooms[0].PricePerNight, rooms[0].Nights, rooms[0].Total, rooms[0].GuestScore!.Value, rooms[0].Stars));
            Assert.Null(rooms[2].GuestScore);
        }

        [Fact]
        public async Task Search_AppliesWishes()
        {
            Assert.All((await Search(place: "swed")).Rooms, r => Assert.Equal(_ice, r.HotelId));
            Assert.Equal(_palace, Assert.Single((await Search(place: "Istanbul")).Rooms).HotelId);
            Assert.Equal(_palace, Assert.Single((await Search(services: [HotelService.Pool, HotelService.PetsAllowed])).Rooms).HotelId);
            Assert.Equal(_palace, Assert.Single((await Search(stars: 5)).Rooms).HotelId);
            Assert.Equal(4, Assert.Single((await Search(category: RoomCategory.Luxury)).Rooms).RoomNumber);
            Assert.Equal(2, (await Search(max: 105)).Total); // 100 + 5% fee.
            Assert.Equal(0, (await Search(max: 104)).Total);
        }

        [Fact]
        public async Task Search_TreatsWildcardsAsText()
        {
            Assert.Equal(_palace, Assert.Single((await Search(place: "100%")).Rooms).HotelId);
            Assert.Empty((await Search(place: "_ce")).Rooms);
        }

        [Theory]
        [InlineData(OrderStatus.Awaiting, false)]
        [InlineData(OrderStatus.PendingPayment, false)]
        [InlineData(OrderStatus.Closed, true)]
        public async Task OccupiedRoom_IsNotOffered(OrderStatus status, bool isFree)
        {
            await Book(_palace, 1, status);

            Assert.Equal(isFree ? 1 : 0, (await Search(place: "Istanbul")).Total);
            await using var context = fixture.CreateContext();
            Assert.Equal(isFree, await new AssistantData(context).GetFreeRoomAsync(_palace, 1, CheckIn, CheckOut) is not null);
            Assert.NotNull(await new AssistantData(context).GetFreeRoomAsync(_palace, 1, CheckIn.AddDays(1), CheckOut));
        }

        [Fact]
        public async Task BusyRoom_IsReplacedByAFreeOneOfTheSameKind()
        {
            await Book(_ice, 1, OrderStatus.Awaiting);

            var (rooms, total) = await Search(place: "Kiruna");

            Assert.Equal(3, total);
            Assert.Equal(2, rooms.Single(r => r.RoomName == "Snow").RoomNumber);
        }

        [Fact]
        public async Task FullHotel_GivesWayToOtherHotelsThatFitTheWishes()
        {
            foreach (var room in new[] { 1, 2, 3, 4 }) await Book(_ice, room, OrderStatus.Awaiting);

            Assert.Equal(_palace, Assert.Single((await Search()).Rooms).HotelId);
            Assert.Equal(_palace, Assert.Single((await Search(stars: 4)).Rooms).HotelId);
            // Nothing free fits the wishes: an empty result, not a busy room.
            Assert.Equal(0, (await Search(place: "Kiruna")).Total);
        }

        [Fact]
        public async Task Hotel_HasScoreAndPriceRange()
        {
            await using var context = fixture.CreateContext();
            var hotel = await new AssistantData(context).GetHotelAsync(_ice);

            Assert.Equal((8.5, 3, 4, 105m, 420m), (hotel!.GuestScore!.Value, hotel.Reviews, hotel.Rooms, hotel.MinPrice!.Value, hotel.MaxPrice!.Value));
            Assert.Contains("Kiruna", hotel.Address);
            Assert.Null(await new AssistantData(context).GetHotelAsync(-1));
        }

        [Fact]
        public async Task Bookings_AreOnlyOfTheGivenUser()
        {
            await Book(_ice, 1, OrderStatus.Awaiting, "me");
            await Book(_ice, 2, OrderStatus.Awaiting, "other");

            await using var context = fixture.CreateContext();
            var booking = Assert.Single(await new AssistantData(context).GetBookingsAsync("me"));
            Assert.Equal(("Ice House", 1, CheckIn), (booking.HotelName, booking.RoomNumber, booking.CheckIn));
        }
    }
}
