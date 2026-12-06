using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace LifePuzzle.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class PantryStoragePlaceAndFrozenOn : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "StoragePlace",
                table: "PantryItems",
                type: "character varying(20)",
                maxLength: 20,
                nullable: true);

            migrationBuilder.AddColumn<DateOnly>(
                name: "FrozenOn",
                table: "PantryItems",
                type: "date",
                nullable: true);

            // Free-text locations that name one of the fixed places (ignoring case and surrounding spaces) keep
            // it; every other location, including blank, becomes null.
            migrationBuilder.Sql(
                """
                UPDATE "PantryItems"
                SET "StoragePlace" = CASE lower(trim("Location"))
                    WHEN 'fridge' THEN 'Fridge'
                    WHEN 'freezer' THEN 'Freezer'
                    WHEN 'cupboard' THEN 'Cupboard'
                    ELSE NULL
                END;
                """);

            migrationBuilder.DropColumn(
                name: "Location",
                table: "PantryItems");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "Location",
                table: "PantryItems",
                type: "character varying(50)",
                maxLength: 50,
                nullable: true);

            migrationBuilder.Sql(
                """
                UPDATE "PantryItems" SET "Location" = "StoragePlace";
                """);

            migrationBuilder.DropColumn(
                name: "FrozenOn",
                table: "PantryItems");

            migrationBuilder.DropColumn(
                name: "StoragePlace",
                table: "PantryItems");
        }
    }
}
