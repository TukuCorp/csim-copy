using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CarbonSim.Data.Migrations
{
    /// <inheritdoc />
    public partial class IntensityAiShareAndCurrency : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "AiDifficulty",
                table: "Sectors",
                type: "INTEGER",
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "AiShare",
                table: "Sectors",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "CarbonIntensityGrowth",
                table: "Sectors",
                type: "TEXT",
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<decimal>(
                name: "CarbonIntensityTarget",
                table: "Sectors",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "CurrencyCode",
                table: "Parameters",
                type: "TEXT",
                maxLength: 3,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "CurrencySymbol",
                table: "Parameters",
                type: "TEXT",
                maxLength: 4,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "ExchangeRate",
                table: "Parameters",
                type: "TEXT",
                nullable: false,
                // A run saved before an exercise could name its currency was shown at one to one.
                defaultValue: 1m);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "AiDifficulty",
                table: "Sectors");

            migrationBuilder.DropColumn(
                name: "AiShare",
                table: "Sectors");

            migrationBuilder.DropColumn(
                name: "CarbonIntensityGrowth",
                table: "Sectors");

            migrationBuilder.DropColumn(
                name: "CarbonIntensityTarget",
                table: "Sectors");

            migrationBuilder.DropColumn(
                name: "CurrencyCode",
                table: "Parameters");

            migrationBuilder.DropColumn(
                name: "CurrencySymbol",
                table: "Parameters");

            migrationBuilder.DropColumn(
                name: "ExchangeRate",
                table: "Parameters");
        }
    }
}
