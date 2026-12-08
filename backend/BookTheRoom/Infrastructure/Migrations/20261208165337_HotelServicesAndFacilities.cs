using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class HotelServicesAndFacilities : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "Type",
                table: "Services",
                type: "character varying(30)",
                maxLength: 30,
                nullable: false,
                defaultValue: "");

            // The old enum was stored as a number: 0 Minibar, 1 ExtraMeals, 2 AirportShuttle, 3 SpaService, 4 PetFriendlyPackage.
            migrationBuilder.Sql("""
                UPDATE "Services" SET "Type" = CASE "ServiceName"
                    WHEN 0 THEN 'Minibar' WHEN 1 THEN 'HalfBoard' WHEN 2 THEN 'AirportShuttle'
                    WHEN 3 THEN 'Spa' WHEN 4 THEN 'PetsAllowed' END;
                -- The new index allows each type once per hotel.
                DELETE FROM "Services" s USING "Services" d
                    WHERE s."HotelId" = d."HotelId" AND s."Type" = d."Type" AND s."Id" > d."Id";
                -- The default was only needed to add the column to existing rows.
                ALTER TABLE "Services" ALTER COLUMN "Type" DROP DEFAULT;
                """);

            migrationBuilder.DropIndex(
                name: "IX_Services_HotelId",
                table: "Services");

            migrationBuilder.DropColumn(
                name: "ServiceName",
                table: "Services");

            migrationBuilder.AlterColumn<string>(
                name: "Description",
                table: "Services",
                type: "character varying(150)",
                maxLength: 150,
                nullable: true,
                oldClrType: typeof(string),
                oldType: "character varying(150)",
                oldMaxLength: 150);

            migrationBuilder.Sql("""UPDATE "Services" SET "Description" = NULL WHERE "Description" = '';""");

            migrationBuilder.CreateIndex(
                name: "IX_Services_HotelId_Type",
                table: "Services",
                columns: new[] { "HotelId", "Type" },
                unique: true);

            migrationBuilder.AddCheckConstraint(
                name: "CK_Services_Price",
                table: "Services",
                sql: "\"Price\" >= 0");

            // The pool becomes one of the services.
            migrationBuilder.Sql("""
                INSERT INTO "Services" ("HotelId", "Type", "Price")
                SELECT "Id", 'Pool', 0 FROM "Hotels" WHERE "HasPool";
                """);

            migrationBuilder.DropColumn(
                name: "HasPool",
                table: "Hotels");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "HasPool",
                table: "Hotels",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.Sql("""
                UPDATE "Hotels" h SET "HasPool" = TRUE
                    WHERE EXISTS (SELECT 1 FROM "Services" s WHERE s."HotelId" = h."Id" AND s."Type" = 'Pool');
                """);

            migrationBuilder.DropIndex(
                name: "IX_Services_HotelId_Type",
                table: "Services");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Services_Price",
                table: "Services");

            migrationBuilder.AddColumn<int>(
                name: "ServiceName",
                table: "Services",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            // Types the old enum did not have are lost.
            migrationBuilder.Sql("""
                DELETE FROM "Services" WHERE "Type" NOT IN ('Minibar', 'HalfBoard', 'AirportShuttle', 'Spa', 'PetsAllowed');
                UPDATE "Services" SET "ServiceName" = CASE "Type"
                    WHEN 'Minibar' THEN 0 WHEN 'HalfBoard' THEN 1 WHEN 'AirportShuttle' THEN 2 WHEN 'Spa' THEN 3 ELSE 4 END,
                    "Description" = COALESCE("Description", '');
                """);

            migrationBuilder.DropColumn(
                name: "Type",
                table: "Services");

            migrationBuilder.AlterColumn<string>(
                name: "Description",
                table: "Services",
                type: "character varying(150)",
                maxLength: 150,
                nullable: false,
                defaultValue: "",
                oldClrType: typeof(string),
                oldType: "character varying(150)",
                oldMaxLength: 150,
                oldNullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_Services_HotelId",
                table: "Services",
                column: "HotelId");
        }
    }
}
