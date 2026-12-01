using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Infrastructure.Migrations
{
    /// <summary>
    /// Database-level guarantee against double booking: two orders that hold a room
    /// (Active = 0, Awaiting = 1, PendingPayment = 4) cannot overlap for the same hotel room.
    /// Ranges are half-open [CheckIn, CheckOut), so check-out and the next check-in may share a day.
    /// EF Core cannot model exclusion constraints, hence raw SQL. Keep the status list in sync with
    /// Core.Enums.OrderStatuses.HoldingRoom.
    /// </summary>
    public partial class AddOrderNoOverlapConstraint : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // btree_gist allows plain equality columns (HotelId, RoomNumber) in a GiST constraint.
            migrationBuilder.Sql("CREATE EXTENSION IF NOT EXISTS btree_gist;");

            migrationBuilder.Sql("""
                ALTER TABLE "Orders"
                ADD CONSTRAINT "EX_Orders_NoOverlappingBookings"
                EXCLUDE USING gist (
                    "HotelId" WITH =,
                    "RoomNumber" WITH =,
                    tstzrange("CheckIn", "CheckOut") WITH &&
                )
                WHERE ("Status" IN (0, 1, 4));
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // The extension is left in place: other objects may depend on it.
            migrationBuilder.Sql("""ALTER TABLE "Orders" DROP CONSTRAINT IF EXISTS "EX_Orders_NoOverlappingBookings";""");
        }
    }
}
