using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CarbonSim.Data.Migrations
{
    /// <inheritdoc />
    public partial class ConsoleBatchG : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<decimal>(
                name: "AnnualOutput",
                table: "Units",
                type: "TEXT",
                nullable: true);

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
                name: "IntensityBenchmark",
                table: "Sectors",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "CurrencyCode",
                table: "Parameters",
                type: "TEXT",
                nullable: false,
                // Saved exercises predate the per-exercise currency and played in dollars.
                defaultValue: "USD");

            migrationBuilder.AddColumn<string>(
                name: "CurrencySymbol",
                table: "Parameters",
                type: "TEXT",
                nullable: false,
                defaultValue: "$");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "AnnualOutput",
                table: "Units");

            migrationBuilder.DropColumn(
                name: "AiDifficulty",
                table: "Sectors");

            migrationBuilder.DropColumn(
                name: "AiShare",
                table: "Sectors");

            migrationBuilder.DropColumn(
                name: "IntensityBenchmark",
                table: "Sectors");

            migrationBuilder.DropColumn(
                name: "CurrencyCode",
                table: "Parameters");

            migrationBuilder.DropColumn(
                name: "CurrencySymbol",
                table: "Parameters");
        }
    }
}
