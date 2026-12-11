using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace LifePuzzle.Infrastructure.Persistence.Migrations
{
    /// <summary>
    /// Replaces the fixed GroceryItems.Category enum column with free-text, per-list GroceryCategories.
    /// Each list gets one category per enum value its items used (in enum declaration order), and those
    /// items are linked to it before the old column is dropped.
    /// </summary>
    /// <inheritdoc />
    public partial class GroceryCategoriesPerList : Migration
    {
        // The old enum names (as stored in GroceryItems.Category), their display names and declaration order.
        private const string EnumNames = """
            (VALUES
                ('Produce', 'Produce', 0),
                ('Bakery', 'Bakery', 1),
                ('MeatAndFish', 'Meat & fish', 2),
                ('Dairy', 'Dairy', 3),
                ('Frozen', 'Frozen', 4),
                ('DryGoods', 'Dry goods', 5),
                ('Snacks', 'Snacks', 6),
                ('Drinks', 'Drinks', 7),
                ('Household', 'Household', 8),
                ('Other', 'Other', 9)
            ) AS m("EnumName", "DisplayName", "EnumOrder")
            """;

        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "GroceryCategories",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    GroceryListId = table.Column<Guid>(type: "uuid", nullable: false),
                    Name = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    NormalizedName = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    Position = table.Column<int>(type: "integer", nullable: false),
                    CreatedAtUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    UpdatedAtUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_GroceryCategories", x => x.Id);
                    table.ForeignKey(
                        name: "FK_GroceryCategories_GroceryLists_GroceryListId",
                        column: x => x.GroceryListId,
                        principalTable: "GroceryLists",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.AddColumn<Guid>(
                name: "CategoryId",
                table: "GroceryItems",
                type: "uuid",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_GroceryItems_CategoryId",
                table: "GroceryItems",
                column: "CategoryId");

            migrationBuilder.CreateIndex(
                name: "IX_GroceryCategories_GroceryListId_NormalizedName",
                table: "GroceryCategories",
                columns: new[] { "GroceryListId", "NormalizedName" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_GroceryCategories_GroceryListId_Position",
                table: "GroceryCategories",
                columns: new[] { "GroceryListId", "Position" });

            // One category per distinct enum value a list's items used, positioned 0..n-1 in enum order.
            // (gen_random_uuid() is built in from Postgres 13; the project runs on 16.)
            migrationBuilder.Sql($"""
                INSERT INTO "GroceryCategories" ("Id", "GroceryListId", "Name", "NormalizedName", "Position", "CreatedAtUtc")
                SELECT
                    gen_random_uuid(),
                    used."GroceryListId",
                    m."DisplayName",
                    upper(m."DisplayName"),
                    (row_number() OVER (PARTITION BY used."GroceryListId" ORDER BY m."EnumOrder") - 1)::integer,
                    now()
                FROM (
                    SELECT DISTINCT "GroceryListId", "Category"
                    FROM "GroceryItems"
                    WHERE "Category" IS NOT NULL
                ) AS used
                JOIN {EnumNames} ON m."EnumName" = used."Category";
                """);

            migrationBuilder.Sql($"""
                UPDATE "GroceryItems" AS i
                SET "CategoryId" = c."Id"
                FROM "GroceryCategories" AS c, {EnumNames}
                WHERE i."Category" = m."EnumName"
                    AND c."GroceryListId" = i."GroceryListId"
                    AND c."NormalizedName" = upper(m."DisplayName");
                """);

            migrationBuilder.DropColumn(
                name: "Category",
                table: "GroceryItems");

            migrationBuilder.AddForeignKey(
                name: "FK_GroceryItems_GroceryCategories_CategoryId",
                table: "GroceryItems",
                column: "CategoryId",
                principalTable: "GroceryCategories",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_GroceryItems_GroceryCategories_CategoryId",
                table: "GroceryItems");

            migrationBuilder.AddColumn<string>(
                name: "Category",
                table: "GroceryItems",
                type: "character varying(20)",
                maxLength: 20,
                nullable: true);

            // Categories named like one of the old enum values map back to it; free-text ones become uncategorized.
            migrationBuilder.Sql($"""
                UPDATE "GroceryItems" AS i
                SET "Category" = m."EnumName"
                FROM "GroceryCategories" AS c, {EnumNames}
                WHERE i."CategoryId" = c."Id"
                    AND c."NormalizedName" = upper(m."DisplayName");
                """);

            migrationBuilder.DropTable(
                name: "GroceryCategories");

            migrationBuilder.DropIndex(
                name: "IX_GroceryItems_CategoryId",
                table: "GroceryItems");

            migrationBuilder.DropColumn(
                name: "CategoryId",
                table: "GroceryItems");
        }
    }
}
