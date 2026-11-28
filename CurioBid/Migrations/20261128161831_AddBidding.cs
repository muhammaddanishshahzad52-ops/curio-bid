using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CurioBid.Migrations
{
    /// <inheritdoc />
    public partial class AddBidding : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<decimal>(
                name: "CurrentBid",
                table: "Listings",
                type: "decimal(18,2)",
                precision: 18,
                scale: 2,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<string>(
                name: "HighBidderId",
                table: "Listings",
                type: "nvarchar(450)",
                nullable: true);

            migrationBuilder.AddColumn<byte[]>(
                name: "RowVersion",
                table: "Listings",
                type: "rowversion",
                rowVersion: true,
                nullable: false,
                defaultValue: new byte[0]);

            migrationBuilder.CreateTable(
                name: "Bids",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    ListingId = table.Column<int>(type: "int", nullable: false),
                    BidderId = table.Column<string>(type: "nvarchar(450)", nullable: false),
                    Amount = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    PlacedAt = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Bids", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Bids_AspNetUsers_BidderId",
                        column: x => x.BidderId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Bids_Listings_ListingId",
                        column: x => x.ListingId,
                        principalTable: "Listings",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Listings_HighBidderId",
                table: "Listings",
                column: "HighBidderId");

            migrationBuilder.CreateIndex(
                name: "IX_Listings_Status_AuctionEndsAt",
                table: "Listings",
                columns: new[] { "Status", "AuctionEndsAt" });

            migrationBuilder.CreateIndex(
                name: "IX_Bids_BidderId",
                table: "Bids",
                column: "BidderId");

            migrationBuilder.CreateIndex(
                name: "IX_Bids_ListingId_Amount",
                table: "Bids",
                columns: new[] { "ListingId", "Amount" });

            migrationBuilder.AddForeignKey(
                name: "FK_Listings_AspNetUsers_HighBidderId",
                table: "Listings",
                column: "HighBidderId",
                principalTable: "AspNetUsers",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Listings_AspNetUsers_HighBidderId",
                table: "Listings");

            migrationBuilder.DropTable(
                name: "Bids");

            migrationBuilder.DropIndex(
                name: "IX_Listings_HighBidderId",
                table: "Listings");

            migrationBuilder.DropIndex(
                name: "IX_Listings_Status_AuctionEndsAt",
                table: "Listings");

            migrationBuilder.DropColumn(
                name: "CurrentBid",
                table: "Listings");

            migrationBuilder.DropColumn(
                name: "HighBidderId",
                table: "Listings");

            migrationBuilder.DropColumn(
                name: "RowVersion",
                table: "Listings");
        }
    }
}
