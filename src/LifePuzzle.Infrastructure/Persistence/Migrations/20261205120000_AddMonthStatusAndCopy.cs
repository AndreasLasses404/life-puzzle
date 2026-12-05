using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace LifePuzzle.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddMonthStatusAndCopy : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Months that exist before this migration have been in use, so they start as Open (new ones start as New).
            migrationBuilder.AddColumn<string>(
                name: "Status",
                table: "Months",
                type: "character varying(20)",
                maxLength: 20,
                nullable: false,
                defaultValue: "Open");

            // The model has no database default; every insert sets the status explicitly.
            migrationBuilder.Sql("ALTER TABLE \"Months\" ALTER COLUMN \"Status\" DROP DEFAULT;");

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "SettledAtUtc",
                table: "Months",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "CopiedFromMonthId",
                table: "Months",
                type: "uuid",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_Months_CopiedFromMonthId",
                table: "Months",
                column: "CopiedFromMonthId");

            migrationBuilder.AddForeignKey(
                name: "FK_Months_Months_CopiedFromMonthId",
                table: "Months",
                column: "CopiedFromMonthId",
                principalTable: "Months",
                principalColumn: "Id",
                onDelete: ReferentialAction.SetNull);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Months_Months_CopiedFromMonthId",
                table: "Months");

            migrationBuilder.DropIndex(
                name: "IX_Months_CopiedFromMonthId",
                table: "Months");

            migrationBuilder.DropColumn(
                name: "CopiedFromMonthId",
                table: "Months");

            migrationBuilder.DropColumn(
                name: "SettledAtUtc",
                table: "Months");

            migrationBuilder.DropColumn(
                name: "Status",
                table: "Months");
        }
    }
}
