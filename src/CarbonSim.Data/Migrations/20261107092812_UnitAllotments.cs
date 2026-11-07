using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CarbonSim.Data.Migrations
{
    /// <inheritdoc />
    public partial class UnitAllotments : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "UnitAllotments",
                columns: table => new
                {
                    SimulationId = table.Column<Guid>(type: "TEXT", nullable: false),
                    UnitId = table.Column<int>(type: "INTEGER", nullable: false),
                    ProductKind = table.Column<int>(type: "INTEGER", nullable: false),
                    Vintage = table.Column<int>(type: "INTEGER", nullable: false),
                    Volume = table.Column<decimal>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_UnitAllotments", x => new { x.SimulationId, x.UnitId, x.ProductKind, x.Vintage });
                    table.ForeignKey(
                        name: "FK_UnitAllotments_Units_SimulationId_UnitId",
                        columns: x => new { x.SimulationId, x.UnitId },
                        principalTable: "Units",
                        principalColumns: new[] { "SimulationId", "UnitId" },
                        onDelete: ReferentialAction.Cascade);
                });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "UnitAllotments");
        }
    }
}
