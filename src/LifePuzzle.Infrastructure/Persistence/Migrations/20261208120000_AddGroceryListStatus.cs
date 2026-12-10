using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace LifePuzzle.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddGroceryListStatus : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_GroceryLists_HouseholdId_CreatedAtUtc",
                table: "GroceryLists");

            // Every list that exists before this migration is still being used, so it starts as Active.
            migrationBuilder.AddColumn<string>(
                name: "Status",
                table: "GroceryLists",
                type: "character varying(20)",
                maxLength: 20,
                nullable: false,
                defaultValue: "Active");

            // The model has no database default; every insert sets the status explicitly.
            migrationBuilder.Sql("ALTER TABLE \"GroceryLists\" ALTER COLUMN \"Status\" DROP DEFAULT;");

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "CompletedAtUtc",
                table: "GroceryLists",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "CompletedByMemberId",
                table: "GroceryLists",
                type: "uuid",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_GroceryLists_CompletedByMemberId",
                table: "GroceryLists",
                column: "CompletedByMemberId");

            migrationBuilder.CreateIndex(
                name: "IX_GroceryLists_HouseholdId_Status_CreatedAtUtc",
                table: "GroceryLists",
                columns: new[] { "HouseholdId", "Status", "CreatedAtUtc" });

            migrationBuilder.AddForeignKey(
                name: "FK_GroceryLists_Members_CompletedByMemberId",
                table: "GroceryLists",
                column: "CompletedByMemberId",
                principalTable: "Members",
                principalColumn: "Id",
                onDelete: ReferentialAction.SetNull);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_GroceryLists_Members_CompletedByMemberId",
                table: "GroceryLists");

            migrationBuilder.DropIndex(
                name: "IX_GroceryLists_CompletedByMemberId",
                table: "GroceryLists");

            migrationBuilder.DropIndex(
                name: "IX_GroceryLists_HouseholdId_Status_CreatedAtUtc",
                table: "GroceryLists");

            migrationBuilder.DropColumn(
                name: "CompletedAtUtc",
                table: "GroceryLists");

            migrationBuilder.DropColumn(
                name: "CompletedByMemberId",
                table: "GroceryLists");

            migrationBuilder.DropColumn(
                name: "Status",
                table: "GroceryLists");

            migrationBuilder.CreateIndex(
                name: "IX_GroceryLists_HouseholdId_CreatedAtUtc",
                table: "GroceryLists",
                columns: new[] { "HouseholdId", "CreatedAtUtc" });
        }
    }
}
