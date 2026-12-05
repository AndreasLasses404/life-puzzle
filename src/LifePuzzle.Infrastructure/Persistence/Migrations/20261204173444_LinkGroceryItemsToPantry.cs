using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace LifePuzzle.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class LinkGroceryItemsToPantry : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "PantryItemId",
                table: "GroceryItems",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "PantryQuantity",
                table: "GroceryItems",
                type: "numeric(12,3)",
                precision: 12,
                scale: 3,
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_GroceryItems_PantryItemId",
                table: "GroceryItems",
                column: "PantryItemId");

            migrationBuilder.AddForeignKey(
                name: "FK_GroceryItems_PantryItems_PantryItemId",
                table: "GroceryItems",
                column: "PantryItemId",
                principalTable: "PantryItems",
                principalColumn: "Id",
                onDelete: ReferentialAction.SetNull);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_GroceryItems_PantryItems_PantryItemId",
                table: "GroceryItems");

            migrationBuilder.DropIndex(
                name: "IX_GroceryItems_PantryItemId",
                table: "GroceryItems");

            migrationBuilder.DropColumn(
                name: "PantryItemId",
                table: "GroceryItems");

            migrationBuilder.DropColumn(
                name: "PantryQuantity",
                table: "GroceryItems");
        }
    }
}
