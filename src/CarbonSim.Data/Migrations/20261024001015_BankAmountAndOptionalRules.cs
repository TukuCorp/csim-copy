using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CarbonSim.Data.Migrations
{
    /// <inheritdoc />
    public partial class BankAmountAndOptionalRules : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<decimal>(
                name: "Bank",
                table: "SurrenderInstructions",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "CarbonPenaltyMultiplier",
                table: "Parameters",
                type: "TEXT",
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<decimal>(
                name: "EmissionVariationRange",
                table: "Parameters",
                type: "TEXT",
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<string>(
                name: "FreeAllocationShareByYear",
                table: "Parameters",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "MarketOrderVariationLimit",
                table: "Parameters",
                type: "TEXT",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "Bank",
                table: "SurrenderInstructions");

            migrationBuilder.DropColumn(
                name: "CarbonPenaltyMultiplier",
                table: "Parameters");

            migrationBuilder.DropColumn(
                name: "EmissionVariationRange",
                table: "Parameters");

            migrationBuilder.DropColumn(
                name: "FreeAllocationShareByYear",
                table: "Parameters");

            migrationBuilder.DropColumn(
                name: "MarketOrderVariationLimit",
                table: "Parameters");
        }
    }
}
