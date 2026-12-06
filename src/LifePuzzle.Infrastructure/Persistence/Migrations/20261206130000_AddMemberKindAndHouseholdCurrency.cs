using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace LifePuzzle.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddMemberKindAndHouseholdCurrency : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Existing members are adults (the model default, so the column keeps its database default like Role).
            migrationBuilder.AddColumn<string>(
                name: "Kind",
                table: "Members",
                type: "character varying(20)",
                maxLength: 20,
                nullable: false,
                defaultValue: "Adult");

            // Existing households get SEK. The model has no database default; every insert sets the currency.
            migrationBuilder.AddColumn<string>(
                name: "Currency",
                table: "Households",
                type: "character varying(3)",
                maxLength: 3,
                nullable: false,
                defaultValue: "SEK");

            migrationBuilder.Sql("ALTER TABLE \"Households\" ALTER COLUMN \"Currency\" DROP DEFAULT;");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "Currency",
                table: "Households");

            migrationBuilder.DropColumn(
                name: "Kind",
                table: "Members");
        }
    }
}
