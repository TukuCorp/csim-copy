using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CarbonSim.Data.Migrations
{
    /// <inheritdoc />
    public partial class SystemsMultiple : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_AbatementMenu_Sectors_SimulationId_Sector",
                table: "AbatementMenu");

            migrationBuilder.DropForeignKey(
                name: "FK_AuctionAwards_AuctionResults_SimulationId_Year_Sequence_Vintage",
                table: "AuctionAwards");

            migrationBuilder.DropForeignKey(
                name: "FK_AuctionBids_Auctions_SimulationId_Year_Sequence",
                table: "AuctionBids");

            migrationBuilder.DropForeignKey(
                name: "FK_AuctionLots_Auctions_SimulationId_Year_Sequence",
                table: "AuctionLots");

            migrationBuilder.DropForeignKey(
                name: "FK_AuctionRejectedBids_AuctionResults_SimulationId_Year_Sequence_Vintage",
                table: "AuctionRejectedBids");

            migrationBuilder.DropForeignKey(
                name: "FK_AuctionResults_Auctions_SimulationId_Year_Sequence",
                table: "AuctionResults");

            migrationBuilder.DropForeignKey(
                name: "FK_BookTrades_OrderBooks_SimulationId_ProductKind_Vintage",
                table: "BookTrades");

            migrationBuilder.DropForeignKey(
                name: "FK_Companies_Sectors_SimulationId_Sector",
                table: "Companies");

            migrationBuilder.DropForeignKey(
                name: "FK_GovernmentIssued_Government_SimulationId",
                table: "GovernmentIssued");

            migrationBuilder.DropForeignKey(
                name: "FK_GovernmentReserves_Government_SimulationId",
                table: "GovernmentReserves");

            migrationBuilder.DropForeignKey(
                name: "FK_OrderBooks_Exchanges_SimulationId",
                table: "OrderBooks");

            migrationBuilder.DropIndex(
                name: "IX_TradingSystems_SimulationId",
                table: "TradingSystems");

            migrationBuilder.DropPrimaryKey(
                name: "PK_Sectors",
                table: "Sectors");

            migrationBuilder.DropPrimaryKey(
                name: "PK_OtcOffers",
                table: "OtcOffers");

            migrationBuilder.DropPrimaryKey(
                name: "PK_Orders",
                table: "Orders");

            migrationBuilder.DropPrimaryKey(
                name: "PK_OrderBooks",
                table: "OrderBooks");

            migrationBuilder.DropPrimaryKey(
                name: "PK_LedgerGrantedYears",
                table: "LedgerGrantedYears");

            migrationBuilder.DropPrimaryKey(
                name: "PK_LedgerEscrowed",
                table: "LedgerEscrowed");

            migrationBuilder.DropPrimaryKey(
                name: "PK_LedgerAvailable",
                table: "LedgerAvailable");

            migrationBuilder.DropPrimaryKey(
                name: "PK_JournalTrades",
                table: "JournalTrades");

            migrationBuilder.DropPrimaryKey(
                name: "PK_GovernmentReserves",
                table: "GovernmentReserves");

            migrationBuilder.DropPrimaryKey(
                name: "PK_GovernmentIssued",
                table: "GovernmentIssued");

            migrationBuilder.DropPrimaryKey(
                name: "PK_Government",
                table: "Government");

            migrationBuilder.DropPrimaryKey(
                name: "PK_Fines",
                table: "Fines");

            migrationBuilder.DropPrimaryKey(
                name: "PK_Exchanges",
                table: "Exchanges");

            migrationBuilder.DropIndex(
                name: "IX_Companies_SimulationId_Sector",
                table: "Companies");

            migrationBuilder.DropPrimaryKey(
                name: "PK_CashMovements",
                table: "CashMovements");

            migrationBuilder.DropPrimaryKey(
                name: "PK_BookTrades",
                table: "BookTrades");

            migrationBuilder.DropPrimaryKey(
                name: "PK_BausGrowthBands",
                table: "BausGrowthBands");

            migrationBuilder.DropIndex(
                name: "IX_BausGrowthBands_SimulationId_TradingSystemId",
                table: "BausGrowthBands");

            migrationBuilder.DropPrimaryKey(
                name: "PK_Auctions",
                table: "Auctions");

            migrationBuilder.DropPrimaryKey(
                name: "PK_AuctionResults",
                table: "AuctionResults");

            migrationBuilder.DropPrimaryKey(
                name: "PK_AuctionRejectedBids",
                table: "AuctionRejectedBids");

            migrationBuilder.DropPrimaryKey(
                name: "PK_AuctionLots",
                table: "AuctionLots");

            migrationBuilder.DropPrimaryKey(
                name: "PK_AuctionBids",
                table: "AuctionBids");

            migrationBuilder.DropPrimaryKey(
                name: "PK_AuctionAwards",
                table: "AuctionAwards");

            migrationBuilder.DropPrimaryKey(
                name: "PK_AllocationYears",
                table: "AllocationYears");

            migrationBuilder.DropPrimaryKey(
                name: "PK_AbatementMenu",
                table: "AbatementMenu");

            migrationBuilder.AddColumn<int>(
                name: "TradingSystemId",
                table: "Sectors",
                type: "INTEGER",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<decimal>(
                name: "OffsetsFromOtherSystemsLimit",
                table: "Parameters",
                type: "TEXT",
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<int>(
                name: "TradingSystemId",
                table: "OtcOffers",
                type: "INTEGER",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "TradingSystemId",
                table: "Orders",
                type: "INTEGER",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "TradingSystemId",
                table: "OrderBooks",
                type: "INTEGER",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "TradingSystemId",
                table: "LedgerGrantedYears",
                type: "INTEGER",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "OriginSystemId",
                table: "LedgerEscrowed",
                type: "INTEGER",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "OriginSystemId",
                table: "LedgerAvailable",
                type: "INTEGER",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "TradingSystemId",
                table: "JournalTrades",
                type: "INTEGER",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "TradingSystemId",
                table: "GovernmentReserves",
                type: "INTEGER",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "TradingSystemId",
                table: "GovernmentIssued",
                type: "INTEGER",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "TradingSystemId",
                table: "Government",
                type: "INTEGER",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "TradingSystemId",
                table: "Fines",
                type: "INTEGER",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "TradingSystemId",
                table: "Exchanges",
                type: "INTEGER",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<decimal>(
                name: "OffsetsFromOtherSystems",
                table: "CompanyCompliances",
                type: "TEXT",
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<int>(
                name: "TradingSystemId",
                table: "Companies",
                type: "INTEGER",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "TradingSystemId",
                table: "CashMovements",
                type: "INTEGER",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "TradingSystemId",
                table: "BookTrades",
                type: "INTEGER",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "TradingSystemId",
                table: "Auctions",
                type: "INTEGER",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "TradingSystemId",
                table: "AuctionResults",
                type: "INTEGER",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "TradingSystemId",
                table: "AuctionRejectedBids",
                type: "INTEGER",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "TradingSystemId",
                table: "AuctionLots",
                type: "INTEGER",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "TradingSystemId",
                table: "AuctionBids",
                type: "INTEGER",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "TradingSystemId",
                table: "AuctionAwards",
                type: "INTEGER",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "TradingSystemId",
                table: "AllocationYears",
                type: "INTEGER",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "TradingSystemId",
                table: "AbatementMenu",
                type: "INTEGER",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddPrimaryKey(
                name: "PK_Sectors",
                table: "Sectors",
                columns: new[] { "SimulationId", "TradingSystemId", "Name" });

            migrationBuilder.AddPrimaryKey(
                name: "PK_OtcOffers",
                table: "OtcOffers",
                columns: new[] { "SimulationId", "TradingSystemId", "OfferId" });

            migrationBuilder.AddPrimaryKey(
                name: "PK_Orders",
                table: "Orders",
                columns: new[] { "SimulationId", "TradingSystemId", "OrderId" });

            migrationBuilder.AddPrimaryKey(
                name: "PK_OrderBooks",
                table: "OrderBooks",
                columns: new[] { "SimulationId", "TradingSystemId", "ProductKind", "Vintage" });

            migrationBuilder.AddPrimaryKey(
                name: "PK_LedgerGrantedYears",
                table: "LedgerGrantedYears",
                columns: new[] { "SimulationId", "TradingSystemId", "Year" });

            migrationBuilder.AddPrimaryKey(
                name: "PK_LedgerEscrowed",
                table: "LedgerEscrowed",
                columns: new[] { "SimulationId", "CompanyId", "ProductKind", "Vintage", "OriginSystemId" });

            migrationBuilder.AddPrimaryKey(
                name: "PK_LedgerAvailable",
                table: "LedgerAvailable",
                columns: new[] { "SimulationId", "CompanyId", "ProductKind", "Vintage", "OriginSystemId" });

            migrationBuilder.AddPrimaryKey(
                name: "PK_JournalTrades",
                table: "JournalTrades",
                columns: new[] { "SimulationId", "TradingSystemId", "Sequence" });

            migrationBuilder.AddPrimaryKey(
                name: "PK_GovernmentReserves",
                table: "GovernmentReserves",
                columns: new[] { "SimulationId", "TradingSystemId", "Vintage" });

            migrationBuilder.AddPrimaryKey(
                name: "PK_GovernmentIssued",
                table: "GovernmentIssued",
                columns: new[] { "SimulationId", "TradingSystemId", "Vintage" });

            migrationBuilder.AddPrimaryKey(
                name: "PK_Government",
                table: "Government",
                columns: new[] { "SimulationId", "TradingSystemId" });

            migrationBuilder.AddPrimaryKey(
                name: "PK_Fines",
                table: "Fines",
                columns: new[] { "SimulationId", "TradingSystemId", "FineId" });

            migrationBuilder.AddPrimaryKey(
                name: "PK_Exchanges",
                table: "Exchanges",
                columns: new[] { "SimulationId", "TradingSystemId" });

            migrationBuilder.AddPrimaryKey(
                name: "PK_CashMovements",
                table: "CashMovements",
                columns: new[] { "SimulationId", "TradingSystemId", "Sequence" });

            migrationBuilder.AddPrimaryKey(
                name: "PK_BookTrades",
                table: "BookTrades",
                columns: new[] { "SimulationId", "TradingSystemId", "ProductKind", "Vintage", "Sequence" });

            migrationBuilder.AddPrimaryKey(
                name: "PK_BausGrowthBands",
                table: "BausGrowthBands",
                columns: new[] { "SimulationId", "TradingSystemId", "BausGrowthId" });

            migrationBuilder.AddPrimaryKey(
                name: "PK_Auctions",
                table: "Auctions",
                columns: new[] { "SimulationId", "TradingSystemId", "Year", "Sequence" });

            migrationBuilder.AddPrimaryKey(
                name: "PK_AuctionResults",
                table: "AuctionResults",
                columns: new[] { "SimulationId", "TradingSystemId", "Year", "Sequence", "Vintage" });

            migrationBuilder.AddPrimaryKey(
                name: "PK_AuctionRejectedBids",
                table: "AuctionRejectedBids",
                columns: new[] { "SimulationId", "TradingSystemId", "Year", "Sequence", "Vintage", "BidId" });

            migrationBuilder.AddPrimaryKey(
                name: "PK_AuctionLots",
                table: "AuctionLots",
                columns: new[] { "SimulationId", "TradingSystemId", "Year", "Sequence", "Vintage" });

            migrationBuilder.AddPrimaryKey(
                name: "PK_AuctionBids",
                table: "AuctionBids",
                columns: new[] { "SimulationId", "TradingSystemId", "Year", "Sequence", "BidId" });

            migrationBuilder.AddPrimaryKey(
                name: "PK_AuctionAwards",
                table: "AuctionAwards",
                columns: new[] { "SimulationId", "TradingSystemId", "Year", "Sequence", "Vintage", "BidId" });

            migrationBuilder.AddPrimaryKey(
                name: "PK_AllocationYears",
                table: "AllocationYears",
                columns: new[] { "SimulationId", "TradingSystemId", "Year" });

            migrationBuilder.AddPrimaryKey(
                name: "PK_AbatementMenu",
                table: "AbatementMenu",
                columns: new[] { "SimulationId", "TradingSystemId", "Sector", "Code" });

            migrationBuilder.AddForeignKey(
                name: "FK_AbatementMenu_Simulations_SimulationId",
                table: "AbatementMenu",
                column: "SimulationId",
                principalTable: "Simulations",
                principalColumn: "SimulationId",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_AuctionAwards_Simulations_SimulationId",
                table: "AuctionAwards",
                column: "SimulationId",
                principalTable: "Simulations",
                principalColumn: "SimulationId",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_AuctionBids_Simulations_SimulationId",
                table: "AuctionBids",
                column: "SimulationId",
                principalTable: "Simulations",
                principalColumn: "SimulationId",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_AuctionLots_Simulations_SimulationId",
                table: "AuctionLots",
                column: "SimulationId",
                principalTable: "Simulations",
                principalColumn: "SimulationId",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_AuctionRejectedBids_Simulations_SimulationId",
                table: "AuctionRejectedBids",
                column: "SimulationId",
                principalTable: "Simulations",
                principalColumn: "SimulationId",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_AuctionResults_Simulations_SimulationId",
                table: "AuctionResults",
                column: "SimulationId",
                principalTable: "Simulations",
                principalColumn: "SimulationId",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_BookTrades_Simulations_SimulationId",
                table: "BookTrades",
                column: "SimulationId",
                principalTable: "Simulations",
                principalColumn: "SimulationId",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_GovernmentIssued_Simulations_SimulationId",
                table: "GovernmentIssued",
                column: "SimulationId",
                principalTable: "Simulations",
                principalColumn: "SimulationId",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_GovernmentReserves_Simulations_SimulationId",
                table: "GovernmentReserves",
                column: "SimulationId",
                principalTable: "Simulations",
                principalColumn: "SimulationId",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_OrderBooks_Simulations_SimulationId",
                table: "OrderBooks",
                column: "SimulationId",
                principalTable: "Simulations",
                principalColumn: "SimulationId",
                onDelete: ReferentialAction.Cascade);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_AbatementMenu_Simulations_SimulationId",
                table: "AbatementMenu");

            migrationBuilder.DropForeignKey(
                name: "FK_AuctionAwards_Simulations_SimulationId",
                table: "AuctionAwards");

            migrationBuilder.DropForeignKey(
                name: "FK_AuctionBids_Simulations_SimulationId",
                table: "AuctionBids");

            migrationBuilder.DropForeignKey(
                name: "FK_AuctionLots_Simulations_SimulationId",
                table: "AuctionLots");

            migrationBuilder.DropForeignKey(
                name: "FK_AuctionRejectedBids_Simulations_SimulationId",
                table: "AuctionRejectedBids");

            migrationBuilder.DropForeignKey(
                name: "FK_AuctionResults_Simulations_SimulationId",
                table: "AuctionResults");

            migrationBuilder.DropForeignKey(
                name: "FK_BookTrades_Simulations_SimulationId",
                table: "BookTrades");

            migrationBuilder.DropForeignKey(
                name: "FK_GovernmentIssued_Simulations_SimulationId",
                table: "GovernmentIssued");

            migrationBuilder.DropForeignKey(
                name: "FK_GovernmentReserves_Simulations_SimulationId",
                table: "GovernmentReserves");

            migrationBuilder.DropForeignKey(
                name: "FK_OrderBooks_Simulations_SimulationId",
                table: "OrderBooks");

            migrationBuilder.DropPrimaryKey(
                name: "PK_Sectors",
                table: "Sectors");

            migrationBuilder.DropPrimaryKey(
                name: "PK_OtcOffers",
                table: "OtcOffers");

            migrationBuilder.DropPrimaryKey(
                name: "PK_Orders",
                table: "Orders");

            migrationBuilder.DropPrimaryKey(
                name: "PK_OrderBooks",
                table: "OrderBooks");

            migrationBuilder.DropPrimaryKey(
                name: "PK_LedgerGrantedYears",
                table: "LedgerGrantedYears");

            migrationBuilder.DropPrimaryKey(
                name: "PK_LedgerEscrowed",
                table: "LedgerEscrowed");

            migrationBuilder.DropPrimaryKey(
                name: "PK_LedgerAvailable",
                table: "LedgerAvailable");

            migrationBuilder.DropPrimaryKey(
                name: "PK_JournalTrades",
                table: "JournalTrades");

            migrationBuilder.DropPrimaryKey(
                name: "PK_GovernmentReserves",
                table: "GovernmentReserves");

            migrationBuilder.DropPrimaryKey(
                name: "PK_GovernmentIssued",
                table: "GovernmentIssued");

            migrationBuilder.DropPrimaryKey(
                name: "PK_Government",
                table: "Government");

            migrationBuilder.DropPrimaryKey(
                name: "PK_Fines",
                table: "Fines");

            migrationBuilder.DropPrimaryKey(
                name: "PK_Exchanges",
                table: "Exchanges");

            migrationBuilder.DropPrimaryKey(
                name: "PK_CashMovements",
                table: "CashMovements");

            migrationBuilder.DropPrimaryKey(
                name: "PK_BookTrades",
                table: "BookTrades");

            migrationBuilder.DropPrimaryKey(
                name: "PK_BausGrowthBands",
                table: "BausGrowthBands");

            migrationBuilder.DropPrimaryKey(
                name: "PK_Auctions",
                table: "Auctions");

            migrationBuilder.DropPrimaryKey(
                name: "PK_AuctionResults",
                table: "AuctionResults");

            migrationBuilder.DropPrimaryKey(
                name: "PK_AuctionRejectedBids",
                table: "AuctionRejectedBids");

            migrationBuilder.DropPrimaryKey(
                name: "PK_AuctionLots",
                table: "AuctionLots");

            migrationBuilder.DropPrimaryKey(
                name: "PK_AuctionBids",
                table: "AuctionBids");

            migrationBuilder.DropPrimaryKey(
                name: "PK_AuctionAwards",
                table: "AuctionAwards");

            migrationBuilder.DropPrimaryKey(
                name: "PK_AllocationYears",
                table: "AllocationYears");

            migrationBuilder.DropPrimaryKey(
                name: "PK_AbatementMenu",
                table: "AbatementMenu");

            migrationBuilder.DropColumn(
                name: "TradingSystemId",
                table: "Sectors");

            migrationBuilder.DropColumn(
                name: "OffsetsFromOtherSystemsLimit",
                table: "Parameters");

            migrationBuilder.DropColumn(
                name: "TradingSystemId",
                table: "OtcOffers");

            migrationBuilder.DropColumn(
                name: "TradingSystemId",
                table: "Orders");

            migrationBuilder.DropColumn(
                name: "TradingSystemId",
                table: "OrderBooks");

            migrationBuilder.DropColumn(
                name: "TradingSystemId",
                table: "LedgerGrantedYears");

            migrationBuilder.DropColumn(
                name: "OriginSystemId",
                table: "LedgerEscrowed");

            migrationBuilder.DropColumn(
                name: "OriginSystemId",
                table: "LedgerAvailable");

            migrationBuilder.DropColumn(
                name: "TradingSystemId",
                table: "JournalTrades");

            migrationBuilder.DropColumn(
                name: "TradingSystemId",
                table: "GovernmentReserves");

            migrationBuilder.DropColumn(
                name: "TradingSystemId",
                table: "GovernmentIssued");

            migrationBuilder.DropColumn(
                name: "TradingSystemId",
                table: "Government");

            migrationBuilder.DropColumn(
                name: "TradingSystemId",
                table: "Fines");

            migrationBuilder.DropColumn(
                name: "TradingSystemId",
                table: "Exchanges");

            migrationBuilder.DropColumn(
                name: "OffsetsFromOtherSystems",
                table: "CompanyCompliances");

            migrationBuilder.DropColumn(
                name: "TradingSystemId",
                table: "Companies");

            migrationBuilder.DropColumn(
                name: "TradingSystemId",
                table: "CashMovements");

            migrationBuilder.DropColumn(
                name: "TradingSystemId",
                table: "BookTrades");

            migrationBuilder.DropColumn(
                name: "TradingSystemId",
                table: "Auctions");

            migrationBuilder.DropColumn(
                name: "TradingSystemId",
                table: "AuctionResults");

            migrationBuilder.DropColumn(
                name: "TradingSystemId",
                table: "AuctionRejectedBids");

            migrationBuilder.DropColumn(
                name: "TradingSystemId",
                table: "AuctionLots");

            migrationBuilder.DropColumn(
                name: "TradingSystemId",
                table: "AuctionBids");

            migrationBuilder.DropColumn(
                name: "TradingSystemId",
                table: "AuctionAwards");

            migrationBuilder.DropColumn(
                name: "TradingSystemId",
                table: "AllocationYears");

            migrationBuilder.DropColumn(
                name: "TradingSystemId",
                table: "AbatementMenu");

            migrationBuilder.AddPrimaryKey(
                name: "PK_Sectors",
                table: "Sectors",
                columns: new[] { "SimulationId", "Name" });

            migrationBuilder.AddPrimaryKey(
                name: "PK_OtcOffers",
                table: "OtcOffers",
                columns: new[] { "SimulationId", "OfferId" });

            migrationBuilder.AddPrimaryKey(
                name: "PK_Orders",
                table: "Orders",
                columns: new[] { "SimulationId", "OrderId" });

            migrationBuilder.AddPrimaryKey(
                name: "PK_OrderBooks",
                table: "OrderBooks",
                columns: new[] { "SimulationId", "ProductKind", "Vintage" });

            migrationBuilder.AddPrimaryKey(
                name: "PK_LedgerGrantedYears",
                table: "LedgerGrantedYears",
                columns: new[] { "SimulationId", "Year" });

            migrationBuilder.AddPrimaryKey(
                name: "PK_LedgerEscrowed",
                table: "LedgerEscrowed",
                columns: new[] { "SimulationId", "CompanyId", "ProductKind", "Vintage" });

            migrationBuilder.AddPrimaryKey(
                name: "PK_LedgerAvailable",
                table: "LedgerAvailable",
                columns: new[] { "SimulationId", "CompanyId", "ProductKind", "Vintage" });

            migrationBuilder.AddPrimaryKey(
                name: "PK_JournalTrades",
                table: "JournalTrades",
                columns: new[] { "SimulationId", "Sequence" });

            migrationBuilder.AddPrimaryKey(
                name: "PK_GovernmentReserves",
                table: "GovernmentReserves",
                columns: new[] { "SimulationId", "Vintage" });

            migrationBuilder.AddPrimaryKey(
                name: "PK_GovernmentIssued",
                table: "GovernmentIssued",
                columns: new[] { "SimulationId", "Vintage" });

            migrationBuilder.AddPrimaryKey(
                name: "PK_Government",
                table: "Government",
                column: "SimulationId");

            migrationBuilder.AddPrimaryKey(
                name: "PK_Fines",
                table: "Fines",
                columns: new[] { "SimulationId", "FineId" });

            migrationBuilder.AddPrimaryKey(
                name: "PK_Exchanges",
                table: "Exchanges",
                column: "SimulationId");

            migrationBuilder.AddPrimaryKey(
                name: "PK_CashMovements",
                table: "CashMovements",
                columns: new[] { "SimulationId", "Sequence" });

            migrationBuilder.AddPrimaryKey(
                name: "PK_BookTrades",
                table: "BookTrades",
                columns: new[] { "SimulationId", "ProductKind", "Vintage", "Sequence" });

            migrationBuilder.AddPrimaryKey(
                name: "PK_BausGrowthBands",
                table: "BausGrowthBands",
                columns: new[] { "SimulationId", "BausGrowthId" });

            migrationBuilder.AddPrimaryKey(
                name: "PK_Auctions",
                table: "Auctions",
                columns: new[] { "SimulationId", "Year", "Sequence" });

            migrationBuilder.AddPrimaryKey(
                name: "PK_AuctionResults",
                table: "AuctionResults",
                columns: new[] { "SimulationId", "Year", "Sequence", "Vintage" });

            migrationBuilder.AddPrimaryKey(
                name: "PK_AuctionRejectedBids",
                table: "AuctionRejectedBids",
                columns: new[] { "SimulationId", "Year", "Sequence", "Vintage", "BidId" });

            migrationBuilder.AddPrimaryKey(
                name: "PK_AuctionLots",
                table: "AuctionLots",
                columns: new[] { "SimulationId", "Year", "Sequence", "Vintage" });

            migrationBuilder.AddPrimaryKey(
                name: "PK_AuctionBids",
                table: "AuctionBids",
                columns: new[] { "SimulationId", "Year", "Sequence", "BidId" });

            migrationBuilder.AddPrimaryKey(
                name: "PK_AuctionAwards",
                table: "AuctionAwards",
                columns: new[] { "SimulationId", "Year", "Sequence", "Vintage", "BidId" });

            migrationBuilder.AddPrimaryKey(
                name: "PK_AllocationYears",
                table: "AllocationYears",
                columns: new[] { "SimulationId", "Year" });

            migrationBuilder.AddPrimaryKey(
                name: "PK_AbatementMenu",
                table: "AbatementMenu",
                columns: new[] { "SimulationId", "Sector", "Code" });

            migrationBuilder.CreateIndex(
                name: "IX_TradingSystems_SimulationId",
                table: "TradingSystems",
                column: "SimulationId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Companies_SimulationId_Sector",
                table: "Companies",
                columns: new[] { "SimulationId", "Sector" });

            migrationBuilder.CreateIndex(
                name: "IX_BausGrowthBands_SimulationId_TradingSystemId",
                table: "BausGrowthBands",
                columns: new[] { "SimulationId", "TradingSystemId" });

            migrationBuilder.AddForeignKey(
                name: "FK_AbatementMenu_Sectors_SimulationId_Sector",
                table: "AbatementMenu",
                columns: new[] { "SimulationId", "Sector" },
                principalTable: "Sectors",
                principalColumns: new[] { "SimulationId", "Name" },
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_AuctionAwards_AuctionResults_SimulationId_Year_Sequence_Vintage",
                table: "AuctionAwards",
                columns: new[] { "SimulationId", "Year", "Sequence", "Vintage" },
                principalTable: "AuctionResults",
                principalColumns: new[] { "SimulationId", "Year", "Sequence", "Vintage" },
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_AuctionBids_Auctions_SimulationId_Year_Sequence",
                table: "AuctionBids",
                columns: new[] { "SimulationId", "Year", "Sequence" },
                principalTable: "Auctions",
                principalColumns: new[] { "SimulationId", "Year", "Sequence" },
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_AuctionLots_Auctions_SimulationId_Year_Sequence",
                table: "AuctionLots",
                columns: new[] { "SimulationId", "Year", "Sequence" },
                principalTable: "Auctions",
                principalColumns: new[] { "SimulationId", "Year", "Sequence" },
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_AuctionRejectedBids_AuctionResults_SimulationId_Year_Sequence_Vintage",
                table: "AuctionRejectedBids",
                columns: new[] { "SimulationId", "Year", "Sequence", "Vintage" },
                principalTable: "AuctionResults",
                principalColumns: new[] { "SimulationId", "Year", "Sequence", "Vintage" },
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_AuctionResults_Auctions_SimulationId_Year_Sequence",
                table: "AuctionResults",
                columns: new[] { "SimulationId", "Year", "Sequence" },
                principalTable: "Auctions",
                principalColumns: new[] { "SimulationId", "Year", "Sequence" },
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_BookTrades_OrderBooks_SimulationId_ProductKind_Vintage",
                table: "BookTrades",
                columns: new[] { "SimulationId", "ProductKind", "Vintage" },
                principalTable: "OrderBooks",
                principalColumns: new[] { "SimulationId", "ProductKind", "Vintage" },
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_Companies_Sectors_SimulationId_Sector",
                table: "Companies",
                columns: new[] { "SimulationId", "Sector" },
                principalTable: "Sectors",
                principalColumns: new[] { "SimulationId", "Name" },
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_GovernmentIssued_Government_SimulationId",
                table: "GovernmentIssued",
                column: "SimulationId",
                principalTable: "Government",
                principalColumn: "SimulationId",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_GovernmentReserves_Government_SimulationId",
                table: "GovernmentReserves",
                column: "SimulationId",
                principalTable: "Government",
                principalColumn: "SimulationId",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_OrderBooks_Exchanges_SimulationId",
                table: "OrderBooks",
                column: "SimulationId",
                principalTable: "Exchanges",
                principalColumn: "SimulationId",
                onDelete: ReferentialAction.Cascade);
        }
    }
}
