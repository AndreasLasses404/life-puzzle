using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace LifePuzzle.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class GroceryCategoryAndShopper : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "Category",
                table: "GroceryItems",
                type: "character varying(20)",
                maxLength: 20,
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "ShopperMemberId",
                table: "GroceryLists",
                type: "uuid",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_GroceryLists_ShopperMemberId",
                table: "GroceryLists",
                column: "ShopperMemberId");

            migrationBuilder.AddForeignKey(
                name: "FK_GroceryLists_Members_ShopperMemberId",
                table: "GroceryLists",
                column: "ShopperMemberId",
                principalTable: "Members",
                principalColumn: "Id",
                onDelete: ReferentialAction.SetNull);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_GroceryLists_Members_ShopperMemberId",
                table: "GroceryLists");

            migrationBuilder.DropIndex(
                name: "IX_GroceryLists_ShopperMemberId",
                table: "GroceryLists");

            migrationBuilder.DropColumn(
                name: "Category",
                table: "GroceryItems");

            migrationBuilder.DropColumn(
                name: "ShopperMemberId",
                table: "GroceryLists");
        }
    }
}
