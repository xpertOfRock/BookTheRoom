using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class OrderExtras : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "OrderExtras",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    OrderId = table.Column<int>(type: "integer", nullable: false),
                    Type = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    Price = table.Column<decimal>(type: "numeric(18,2)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_OrderExtras", x => x.Id);
                    table.CheckConstraint("CK_OrderExtras_Price", "\"Price\" >= 0");
                    table.ForeignKey(
                        name: "FK_OrderExtras_Orders_OrderId",
                        column: x => x.OrderId,
                        principalTable: "Orders",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_OrderExtras_OrderId_Type",
                table: "OrderExtras",
                columns: new[] { "OrderId", "Type" },
                unique: true);

            // The old flags become extras with what the guest paid for them: each flag added 3% of the room price
            // to a total of nights * price * (1.05 + 0.03 per flag). "Meals" is closest to breakfast.
            migrationBuilder.Sql("""
                INSERT INTO "OrderExtras" ("OrderId", "Type", "Price")
                SELECT o."Id", x.type,
                       ROUND(o."OverallPrice" * 0.03 / (1.05 + 0.03 * (o."MealsIncluded"::int + o."MinibarIncluded"::int)), 2)
                FROM "Orders" o
                CROSS JOIN LATERAL (VALUES ('Breakfast', o."MealsIncluded"), ('Minibar', o."MinibarIncluded")) AS x(type, chosen)
                WHERE x.chosen;
                """);

            migrationBuilder.DropColumn(
                name: "MealsIncluded",
                table: "Orders");

            migrationBuilder.DropColumn(
                name: "MinibarIncluded",
                table: "Orders");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "MealsIncluded",
                table: "Orders",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "MinibarIncluded",
                table: "Orders",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            // Only these two extras existed before; the others are lost (the price stays in OverallPrice).
            migrationBuilder.Sql("""
                UPDATE "Orders" o SET
                    "MealsIncluded" = EXISTS (SELECT 1 FROM "OrderExtras" e WHERE e."OrderId" = o."Id" AND e."Type" IN ('Breakfast', 'HalfBoard', 'AllInclusive')),
                    "MinibarIncluded" = EXISTS (SELECT 1 FROM "OrderExtras" e WHERE e."OrderId" = o."Id" AND e."Type" = 'Minibar');
                """);

            migrationBuilder.DropTable(
                name: "OrderExtras");
        }
    }
}
