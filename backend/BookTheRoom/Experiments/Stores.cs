using Core.Entities;
using Core.Enums;
using Core.ValueObjects;
using Infrastructure;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using PartnerChannel;

namespace Experiments
{
    /// <summary>Three databases of one experiment variant: the site and two partners.</summary>
    public sealed class Stores(string server, string variant)
    {
        public static readonly string[] Partners = ["partner1", "partner2"];
        public const int Rooms = 20;
        public int HotelId { get; private set; }

        private string Connection(string database) =>
            new NpgsqlConnectionStringBuilder(server) { Database = $"{variant}_{database}", MaxPoolSize = 60 }.ConnectionString;

        public ApplicationDbContext Main() =>
            new(new DbContextOptionsBuilder<ApplicationDbContext>().UseNpgsql(Connection("main")).Options);

        public ChannelDbContext Partner(string name) =>
            new(new DbContextOptionsBuilder<ChannelDbContext>().UseNpgsql(Connection(name)).Options);

        /// <param name="withConstraints">False removes everything that keeps the data correct at the database level.</param>
        public async Task CreateAsync(bool withConstraints)
        {
            await using var main = Main();
            await main.Database.MigrateAsync();

            var hotel = new Hotel
            {
                Name = "Experiment", Description = "-", Rating = 3, Images = [], Address = new Address("-", "-", "-", "-", "-")
            };
            main.Hotels.Add(hotel);
            await main.SaveChangesAsync();
            HotelId = hotel.Id;

            for (var number = 1; number <= Rooms; number++)
                main.Rooms.Add(new Room { HotelId = HotelId, Number = number, Name = "-", Description = "-", Price = 100, Images = [], Category = RoomCategory.OneBedApartments });
            await main.SaveChangesAsync();

            if (!withConstraints)
                await main.Database.ExecuteSqlRawAsync("""
                    ALTER TABLE "Orders" DROP CONSTRAINT "EX_Orders_NoOverlappingBookings";
                    DROP INDEX "IX_Orders_ChannelReservationId";
                    """);

            foreach (var name in Partners)
            {
                await using var partner = Partner(name);
                await partner.Database.MigrateAsync();

                for (var number = 1; number <= Rooms; number++)
                    partner.Rooms.Add(new ChannelRoom { HotelId = HotelId, Number = number, HotelName = "-", City = "-", Name = "-", Price = 100, IsActive = true });
                await partner.SaveChangesAsync();

                if (!withConstraints)
                    await partner.Database.ExecuteSqlRawAsync("""ALTER TABLE "Reservations" DROP CONSTRAINT "EX_Reservations_NoOverlap";""");
            }
        }

        public async Task ClearAsync()
        {
            await using var main = Main();
            await main.Database.ExecuteSqlRawAsync("""TRUNCATE "Orders", "OutboxMessages", "InboxMessages", "Discrepancies", "DiscrepancyAnalyses", "PartnerStatuses";""");

            foreach (var name in Partners)
            {
                await using var partner = Partner(name);
                await partner.Database.ExecuteSqlRawAsync("""TRUNCATE "Reservations", "Blocks", "OutboxMessages", "InboxMessages";""");
            }
        }
    }
}
