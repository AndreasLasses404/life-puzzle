using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace LifePuzzle.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddGroceryItemPosition : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "Position",
                table: "GroceryItems",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            // Backfill: within each (list, category) group (a null category is its own group), number the
            // existing items 0..n-1 oldest first.
            migrationBuilder.Sql(
                """
                UPDATE "GroceryItems" g
                SET "Position" = r.rn - 1
                FROM (
                    SELECT "Id", ROW_NUMBER() OVER (PARTITION BY "GroceryListId", "CategoryId" ORDER BY "CreatedAtUtc", "Id") AS rn
                    FROM "GroceryItems"
                ) r
                WHERE g."Id" = r."Id";
                """);

            migrationBuilder.CreateIndex(
                name: "IX_GroceryItems_GroceryListId_CategoryId_Position",
                table: "GroceryItems",
                columns: new[] { "GroceryListId", "CategoryId", "Position" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_GroceryItems_GroceryListId_CategoryId_Position",
                table: "GroceryItems");

            migrationBuilder.DropColumn(
                name: "Position",
                table: "GroceryItems");
        }
    }
}
