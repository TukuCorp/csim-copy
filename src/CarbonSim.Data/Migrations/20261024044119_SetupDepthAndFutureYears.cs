using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CarbonSim.Data.Migrations
{
    /// <inheritdoc />
    public partial class SetupDepthAndFutureYears : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<decimal>(
                name: "EmissionVariationRange",
                table: "Sectors",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "AutomaticBanking",
                table: "Parameters",
                type: "INTEGER",
                nullable: false,
                // Saved exercises predate the switch and banked automatically, so they keep doing so.
                defaultValue: true);

            migrationBuilder.AddColumn<string>(
                name: "ForwardVintageShares",
                table: "Parameters",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "LinearCapReduction",
                table: "Parameters",
                type: "INTEGER",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "UnlimitedBudget",
                table: "Parameters",
                type: "INTEGER",
                nullable: false,
                defaultValue: false);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "EmissionVariationRange",
                table: "Sectors");

            migrationBuilder.DropColumn(
                name: "AutomaticBanking",
                table: "Parameters");

            migrationBuilder.DropColumn(
                name: "ForwardVintageShares",
                table: "Parameters");

            migrationBuilder.DropColumn(
                name: "LinearCapReduction",
                table: "Parameters");

            migrationBuilder.DropColumn(
                name: "UnlimitedBudget",
                table: "Parameters");
        }
    }
}
