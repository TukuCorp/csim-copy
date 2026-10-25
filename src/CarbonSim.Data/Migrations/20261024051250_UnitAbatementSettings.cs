using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CarbonSim.Data.Migrations
{
    /// <inheritdoc />
    public partial class UnitAbatementSettings : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "AllowReimplement",
                table: "Units",
                type: "INTEGER",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<decimal>(
                name: "MaximumAbatementShare",
                table: "Units",
                type: "TEXT",
                nullable: false,
                // Saved exercises predate the setting and let a unit abate all it emitted, so they keep doing so.
                defaultValue: 1m);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "AllowReimplement",
                table: "Units");

            migrationBuilder.DropColumn(
                name: "MaximumAbatementShare",
                table: "Units");
        }
    }
}
