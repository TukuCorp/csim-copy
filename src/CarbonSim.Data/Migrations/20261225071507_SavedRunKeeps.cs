using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CarbonSim.Data.Migrations
{
    /// <inheritdoc />
    public partial class SavedRunKeeps : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropPrimaryKey(
                name: "PK_ImplementedAbatements",
                table: "ImplementedAbatements");

            migrationBuilder.AddColumn<decimal>(
                name: "AllocationFactor",
                table: "Units",
                type: "TEXT",
                nullable: false,
                defaultValue: 1m);

            migrationBuilder.AddPrimaryKey(
                name: "PK_ImplementedAbatements",
                table: "ImplementedAbatements",
                columns: new[] { "SimulationId", "UnitId", "OptionIndex", "ImplementedIn" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropPrimaryKey(
                name: "PK_ImplementedAbatements",
                table: "ImplementedAbatements");

            migrationBuilder.DropColumn(
                name: "AllocationFactor",
                table: "Units");

            migrationBuilder.AddPrimaryKey(
                name: "PK_ImplementedAbatements",
                table: "ImplementedAbatements",
                columns: new[] { "SimulationId", "UnitId", "OptionIndex" });
        }
    }
}
