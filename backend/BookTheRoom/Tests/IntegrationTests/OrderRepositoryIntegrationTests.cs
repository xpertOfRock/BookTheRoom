using Core.Contracts;
using Core.Entities;
using Core.Enums;
using Core.ValueObjects;
using Infrastructure.Data.Repositories;
using Microsoft.EntityFrameworkCore;

namespace Tests.IntegrationTests
{
    /// <summary>
    /// Integration tests for <see cref="OrderRepository"/> against a real PostgreSQL
    /// database spun up via Testcontainers.
    /// These tests verify the overlap check and the exclusion constraint that guarantees
    /// no double booking under concurrency.
    /// </summary>
    [Collection("Database")]
    public class OrderRepositoryIntegrationTests : IClassFixture<DatabaseFixture>
    {
        private readonly DatabaseFixture _fixture;

        public OrderRepositoryIntegrationTests(DatabaseFixture fixture)
        {
            _fixture = fixture;
        }

        // Seeds a hotel and a room so that order tests have valid foreign keys.
        private async Task<(Hotel hotel, Room room)> SeedHotelAndRoomAsync()
        {
            await using var ctx = _fixture.CreateContext();

            var hotel = new Hotel
            {
                Name = $"Test Hotel {Guid.NewGuid():N}",
                Description = "Integration test hotel",
                Rating = 4,
                Address = new Address("Ukraine", "Lviv Oblast", "Lviv", "Test St 1", "79000"),
                Images = new List<string>(),
                Comments = new List<Comment>()
            };

            ctx.Hotels.Add(hotel);
            await ctx.SaveChangesAsync();

            var room = new Room
            {
                HotelId = hotel.Id,
                Number = 101,
                Name = "Standard",
                Description = "A standard room",
                Price = 100m,
                Category = RoomCategory.OneBedApartments,
                Images = new List<string>()
            };

            ctx.Rooms.Add(room);
            await ctx.SaveChangesAsync();

            return (hotel, room);
        }

        private static Order BuildOrder(int hotelId, int roomNumber,
            DateTime checkIn, DateTime checkOut) => new Order
        {
            HotelId = hotelId,
            RoomNumber = roomNumber,
            Email = "test@example.com",
            Phone = "+380000000000",
            FirstName = "John",
            LastName = "Doe",
            CheckIn = checkIn.ToUniversalTime(),
            CheckOut = checkOut.ToUniversalTime(),
            OverallPrice = 200m,
            Status = OrderStatus.Awaiting,
            CreatedAt = DateTime.UtcNow
        };

        [Fact]
        public async Task Add_WhenNoConflict_ReturnsSuccessAndPersistsOrder()
        {
            var (hotel, room) = await SeedHotelAndRoomAsync();
            await using var ctx = _fixture.CreateContext();
            var repo = new OrderRepository(ctx);

            var checkIn = DateTime.UtcNow.Date.AddDays(10);
            var order = BuildOrder(hotel.Id, room.Number, checkIn, checkIn.AddDays(3));

            var result = await repo.Add(order, CancellationToken.None);
            await ctx.SaveChangesAsync();

            Assert.True(result.IsSuccess);
            var saved = await ctx.Orders.FirstOrDefaultAsync(o => o.Id == order.Id);
            Assert.NotNull(saved);
        }

        [Fact]
        public async Task Add_WhenOverlappingBookingExists_ReturnsFail()
        {
            var (hotel, room) = await SeedHotelAndRoomAsync();

            var checkIn = DateTime.UtcNow.Date.AddDays(20);
            var checkOut = checkIn.AddDays(5);

            // Insert first booking directly so it is committed.
            await using (var seedCtx = _fixture.CreateContext())
            {
                var firstOrder = BuildOrder(hotel.Id, room.Number, checkIn, checkOut);
                seedCtx.Orders.Add(firstOrder);
                await seedCtx.SaveChangesAsync();
            }

            // Second attempt overlaps with the first.
            await using var ctx = _fixture.CreateContext();
            var repo = new OrderRepository(ctx);

            var overlapping = BuildOrder(hotel.Id, room.Number,
                checkIn.AddDays(2),  // starts inside the existing booking
                checkOut.AddDays(2));

            var result = await repo.Add(overlapping, CancellationToken.None);

            Assert.False(result.IsSuccess);
            Assert.Equal(ErrorStatuses.ConflictError, ((Core.TasksResults.Fail)result).Status);
        }

        [Fact]
        public async Task Add_WhenBookingsAreAdjacentButNonOverlapping_BothSucceed()
        {
            var (hotel, room) = await SeedHotelAndRoomAsync();

            var firstCheckIn = DateTime.UtcNow.Date.AddDays(30);
            var firstCheckOut = firstCheckIn.AddDays(3);

            await using (var seedCtx = _fixture.CreateContext())
            {
                seedCtx.Orders.Add(BuildOrder(hotel.Id, room.Number, firstCheckIn, firstCheckOut));
                await seedCtx.SaveChangesAsync();
            }

            // Second booking starts exactly on the day the first ends — no overlap.
            await using var ctx = _fixture.CreateContext();
            var repo = new OrderRepository(ctx);

            var adjacent = BuildOrder(hotel.Id, room.Number, firstCheckOut, firstCheckOut.AddDays(3));
            var result = await repo.Add(adjacent, CancellationToken.None);

            Assert.True(result.IsSuccess);
        }

        [Fact]
        public async Task Add_CompletedOrdersAreIgnoredInConflictCheck()
        {
            var (hotel, room) = await SeedHotelAndRoomAsync();

            var checkIn = DateTime.UtcNow.Date.AddDays(40);
            var checkOut = checkIn.AddDays(3);

            // Insert a COMPLETED order for the same dates.
            await using (var seedCtx = _fixture.CreateContext())
            {
                var completed = BuildOrder(hotel.Id, room.Number, checkIn, checkOut);
                completed.Status = OrderStatus.Completed;
                seedCtx.Orders.Add(completed);
                await seedCtx.SaveChangesAsync();
            }

            // A new booking for the same dates should be allowed.
            await using var ctx = _fixture.CreateContext();
            var repo = new OrderRepository(ctx);

            var newOrder = BuildOrder(hotel.Id, room.Number, checkIn, checkOut);
            var result = await repo.Add(newOrder, CancellationToken.None);

            Assert.True(result.IsSuccess);
        }

        [Fact]
        public async Task Add_ConcurrentBookingsForSameRoom_OnlyOneSucceeds()
        {
            // Read Committed, like the application: both transactions may pass the overlap check,
            // but the exclusion constraint lets exactly one INSERT commit.
            var (hotel, room) = await SeedHotelAndRoomAsync();

            var checkIn = DateTime.UtcNow.Date.AddDays(60);
            var checkOut = checkIn.AddDays(3);

            async Task<bool> TryBookAsync()
            {
                await using var ctx = _fixture.CreateContext();
                await ctx.Database.BeginTransactionAsync(System.Data.IsolationLevel.ReadCommitted);

                try
                {
                    var repo = new OrderRepository(ctx);
                    var order = BuildOrder(hotel.Id, room.Number, checkIn, checkOut);

                    var result = await repo.Add(order, CancellationToken.None);

                    if (!result.IsSuccess)
                    {
                        await ctx.Database.CurrentTransaction!.RollbackAsync();
                        return false;
                    }

                    await ctx.SaveChangesAsync();
                    await ctx.Database.CurrentTransaction!.CommitAsync();
                    return true;
                }
                catch
                {
                    // Serialization failure (Npgsql error 40001) or any other exception
                    // counts as a booking failure — the transaction is rolled back.
                    try { await ctx.Database.CurrentTransaction?.RollbackAsync()!; }
                    catch { /* already rolled back */ }

                    return false;
                }
            }

            var results = await Task.WhenAll(TryBookAsync(), TryBookAsync());

            // Exactly one booking must have committed.
            Assert.Equal(1, results.Count(r => r));

            await using var verifyCtx = _fixture.CreateContext();
            var orderCount = await verifyCtx.Orders
                .CountAsync(o => o.HotelId == hotel.Id &&
                                 o.RoomNumber == room.Number &&
                                 o.CheckIn == checkIn.ToUniversalTime());

            Assert.Equal(1, orderCount);
        }

        [Fact]
        public async Task ExclusionConstraint_RejectsOverlappingInsertThatBypassesTheCheck()
        {
            var (hotel, room) = await SeedHotelAndRoomAsync();
            var checkIn = DateTime.UtcNow.Date.AddDays(70);

            await using (var ctx = _fixture.CreateContext())
            {
                ctx.Orders.Add(BuildOrder(hotel.Id, room.Number, checkIn, checkIn.AddDays(3)));
                await ctx.SaveChangesAsync();
            }

            // Insert directly, skipping OrderRepository.Add: only the database can stop it.
            await using var ctx2 = _fixture.CreateContext();
            ctx2.Orders.Add(BuildOrder(hotel.Id, room.Number, checkIn.AddDays(1), checkIn.AddDays(2)));

            var ex = await Assert.ThrowsAsync<DbUpdateException>(() => ctx2.SaveChangesAsync());
            var pg = Assert.IsType<Npgsql.PostgresException>(ex.InnerException);
            Assert.Equal(Npgsql.PostgresErrorCodes.ExclusionViolation, pg.SqlState);
        }

        [Theory]
        [InlineData(OrderStatus.Closed)]
        [InlineData(OrderStatus.Completed)]
        public async Task Add_ClosedOrCompletedOrderDoesNotBlockTheRoom(OrderStatus status)
        {
            var (hotel, room) = await SeedHotelAndRoomAsync();
            var checkIn = DateTime.UtcNow.Date.AddDays(80);

            await using (var ctx = _fixture.CreateContext())
            {
                var released = BuildOrder(hotel.Id, room.Number, checkIn, checkIn.AddDays(3));
                released.Status = status;
                ctx.Orders.Add(released);
                await ctx.SaveChangesAsync();
            }

            await using var ctx2 = _fixture.CreateContext();
            var result = await new OrderRepository(ctx2).Add(
                BuildOrder(hotel.Id, room.Number, checkIn, checkIn.AddDays(3)), CancellationToken.None);
            await ctx2.SaveChangesAsync();

            Assert.True(result.IsSuccess);
        }

        [Fact]
        public async Task GetBookedRoomNumbers_ReturnsOnlyOverlappingRoomHoldingOrdersOfThatHotel()
        {
            var (hotel, room) = await SeedHotelAndRoomAsync();
            var (otherHotel, _) = await SeedHotelAndRoomAsync();
            var checkIn = DateTime.UtcNow.Date.AddDays(90);

            await using (var ctx = _fixture.CreateContext())
            {
                var pending = BuildOrder(hotel.Id, room.Number, checkIn, checkIn.AddDays(2));
                pending.Status = OrderStatus.PendingPayment;
                ctx.Orders.Add(pending);

                // Same room number in another hotel must not affect this hotel.
                ctx.Orders.Add(BuildOrder(otherHotel.Id, room.Number, checkIn, checkIn.AddDays(2)));
                await ctx.SaveChangesAsync();
            }

            await using var readCtx = _fixture.CreateContext();
            var repo = new OrderRepository(readCtx);

            var overlapping = await repo.GetBookedRoomNumbers(
                hotel.Id, checkIn.AddDays(1), checkIn.AddDays(4), CancellationToken.None);
            var adjacent = await repo.GetBookedRoomNumbers(
                hotel.Id, checkIn.AddDays(2), checkIn.AddDays(4), CancellationToken.None);

            Assert.Equal(new[] { room.Number }, overlapping);
            Assert.Empty(adjacent);
        }

        [Fact]
        public async Task CountActiveBookings_CountsOnlyRoomHoldingStatuses()
        {
            var (hotel, room) = await SeedHotelAndRoomAsync();
            var start = DateTime.UtcNow.Date.AddDays(120);

            await using (var ctx = _fixture.CreateContext())
            {
                Order Make(int nightOffset, OrderStatus status, int roomNumber)
                {
                    var o = BuildOrder(hotel.Id, roomNumber, start.AddDays(nightOffset * 3), start.AddDays(nightOffset * 3 + 2));
                    o.Status = status;
                    return o;
                }

                ctx.Orders.AddRange(
                    Make(0, OrderStatus.Awaiting, room.Number),
                    Make(1, OrderStatus.PendingPayment, room.Number),
                    Make(2, OrderStatus.Closed, room.Number),
                    Make(3, OrderStatus.Completed, room.Number),
                    Make(4, OrderStatus.Active, 202)); // another room of the same hotel
                await ctx.SaveChangesAsync();
            }

            await using var readCtx = _fixture.CreateContext();
            var repo = new OrderRepository(readCtx);

            Assert.Equal(3, await repo.CountActiveBookings(hotel.Id));
            Assert.Equal(2, await repo.CountActiveBookings(hotel.Id, room.Number));
            Assert.Equal(0, await repo.CountActiveBookings(hotel.Id, 999));
        }

        [Fact]
        public async Task GetStalePendingPayments_ReturnsOnlyOldPendingOrders()
        {
            var (hotel, room) = await SeedHotelAndRoomAsync();
            var checkIn = DateTime.UtcNow.Date.AddDays(100);

            int staleId;
            await using (var ctx = _fixture.CreateContext())
            {
                var stale = BuildOrder(hotel.Id, room.Number, checkIn, checkIn.AddDays(1));
                stale.Status = OrderStatus.PendingPayment;
                stale.CreatedAt = DateTime.UtcNow.AddHours(-1);

                var fresh = BuildOrder(hotel.Id, room.Number, checkIn.AddDays(5), checkIn.AddDays(6));
                fresh.Status = OrderStatus.PendingPayment;

                ctx.Orders.AddRange(stale, fresh);
                await ctx.SaveChangesAsync();
                staleId = stale.Id;
            }

            await using var readCtx = _fixture.CreateContext();
            var result = await new OrderRepository(readCtx)
                .GetStalePendingPayments(DateTimeOffset.UtcNow.AddMinutes(-15), CancellationToken.None);

            var ours = result.Where(o => o.HotelId == hotel.Id).Select(o => o.Id).ToList();
            Assert.Equal(new[] { staleId }, ours);
        }

        [Fact]
        public async Task Extras_AreSavedWithTheOrder_AndReturnedByGetByIdAndUserOrders()
        {
            var (hotel, room) = await SeedHotelAndRoomAsync();
            var userId = $"user-{Guid.NewGuid():N}";
            var checkIn = DateTime.UtcNow.Date.AddDays(40);
            var order = BuildOrder(hotel.Id, room.Number, checkIn, checkIn.AddDays(2));
            order.UserId = userId;
            order.Extras = [new OrderExtra { Type = HotelService.Breakfast, Price = 40m }, new OrderExtra { Type = HotelService.Parking, Price = 30m }];

            await using (var ctx = _fixture.CreateContext())
            {
                Assert.True((await new OrderRepository(ctx).Add(order, CancellationToken.None)).IsSuccess);
                await ctx.SaveChangesAsync();
            }

            await using var readCtx = _fixture.CreateContext();
            var repo = new OrderRepository(readCtx);

            var byId = await repo.GetById(order.Id);
            Assert.Equal([HotelService.Breakfast, HotelService.Parking], byId.Extras.Select(e => e.Type).OrderBy(t => t.ToString()));

            var userOrders = await repo.GetAllUserOrders(userId, new GetOrdersRequest(null, null, null));
            var listed = Assert.Single(userOrders).Key;
            Assert.Equal(70m, listed.Extras.Sum(e => e.Price));
        }

        [Fact]
        public async Task Extras_SameTypeTwiceInOneOrder_IsRejectedByTheDatabase()
        {
            var (hotel, room) = await SeedHotelAndRoomAsync();
            var checkIn = DateTime.UtcNow.Date.AddDays(50);
            var order = BuildOrder(hotel.Id, room.Number, checkIn, checkIn.AddDays(1));
            order.Extras = [new OrderExtra { Type = HotelService.Spa, Price = 10m }, new OrderExtra { Type = HotelService.Spa, Price = 10m }];

            await using var ctx = _fixture.CreateContext();
            ctx.Orders.Add(order);

            await Assert.ThrowsAsync<DbUpdateException>(() => ctx.SaveChangesAsync());
        }

        [Fact]
        public async Task GetAllUserOrders_LoadsTheFacilitiesOfTheHotel()
        {
            var (hotel, room) = await SeedHotelAndRoomAsync();
            var userId = $"user-{Guid.NewGuid():N}";

            await using (var ctx = _fixture.CreateContext())
            {
                ctx.Services.AddRange(
                    new Service { HotelId = hotel.Id, Type = HotelService.FreeWifi, Price = 0 },
                    new Service { HotelId = hotel.Id, Type = HotelService.Spa, Price = 25 });
                var order = BuildOrder(hotel.Id, room.Number, DateTime.UtcNow.Date.AddDays(60), DateTime.UtcNow.Date.AddDays(61));
                order.UserId = userId;
                ctx.Orders.Add(order);
                await ctx.SaveChangesAsync();
            }

            await using var readCtx = _fixture.CreateContext();
            var (loadedHotel, _) = Assert.Single(await new OrderRepository(readCtx).GetAllUserOrders(userId, new GetOrdersRequest(null, null, null))).Value;

            Assert.Equal([HotelService.FreeWifi, HotelService.Spa], loadedHotel.Services!.Select(s => s.Type).OrderBy(t => t));
        }

        [Theory]
        [InlineData("lviv", 1)]          // city of the hotel, though no status contains it
        [InlineData("TEST HOTEL", 1)]    // hotel name, any case
        [InlineData("awaiting", 1)]      // status, as the enum names it
        [InlineData("upcoming", 1)]      // status, as the profile shows it
        [InlineData("cancelled", 0)]
        [InlineData("no such thing", 0)]
        public async Task GetAllUserOrders_SearchMatchesTheHotelOrTheStatus(string search, int expected)
        {
            var (hotel, room) = await SeedHotelAndRoomAsync();
            var userId = $"user-{Guid.NewGuid():N}";

            await using (var ctx = _fixture.CreateContext())
            {
                var order = BuildOrder(hotel.Id, room.Number, DateTime.UtcNow.Date.AddDays(70), DateTime.UtcNow.Date.AddDays(72));
                order.UserId = userId;
                ctx.Orders.Add(order);
                await ctx.SaveChangesAsync();
            }

            await using var readCtx = _fixture.CreateContext();
            var found = await new OrderRepository(readCtx).GetAllUserOrders(userId, new GetOrdersRequest(search, null, null));

            Assert.Equal(expected, found.Count);
        }
    }
}
