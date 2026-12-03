using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BookingHub.Modules.Search.Infrastructure.Data.Migrations
{
    /// <inheritdoc />
    public partial class InitialSearch : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(
                name: "search");

            migrationBuilder.CreateTable(
                name: "hotel_listings",
                schema: "search",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    City = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    Address = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: false),
                    Stars = table.Column<int>(type: "integer", nullable: false),
                    Description = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_hotel_listings", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "hotel_stats",
                schema: "search",
                columns: table => new
                {
                    HotelId = table.Column<Guid>(type: "uuid", nullable: false),
                    HotelName = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    City = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    TotalBookings = table.Column<int>(type: "integer", nullable: false),
                    TotalRevenue = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    Currency = table.Column<string>(type: "character varying(3)", maxLength: 3, nullable: false, defaultValue: "USD"),
                    LastBookedAtUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    UpdatedAtUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_hotel_stats", x => x.HotelId);
                    table.CheckConstraint("CK_hotel_stats_bookings", "\"TotalBookings\" >= 0");
                    table.CheckConstraint("CK_hotel_stats_revenue", "\"TotalRevenue\" >= 0");
                });

            migrationBuilder.CreateTable(
                name: "room_availabilities",
                schema: "search",
                columns: table => new
                {
                    RoomTypeId = table.Column<Guid>(type: "uuid", nullable: false),
                    Date = table.Column<DateOnly>(type: "date", nullable: false),
                    ReservedCount = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_room_availabilities", x => new { x.RoomTypeId, x.Date });
                    table.CheckConstraint("CK_room_availabilities_reserved", "\"ReservedCount\" >= 0");
                });

            migrationBuilder.CreateTable(
                name: "room_type_listings",
                schema: "search",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    HotelId = table.Column<Guid>(type: "uuid", nullable: false),
                    Name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    Capacity = table.Column<int>(type: "integer", nullable: false),
                    PricePerNight = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    Currency = table.Column<string>(type: "character varying(3)", maxLength: 3, nullable: false, defaultValue: "USD"),
                    Count = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_room_type_listings", x => x.Id);
                    table.ForeignKey(
                        name: "FK_room_type_listings_hotel_listings_HotelId",
                        column: x => x.HotelId,
                        principalSchema: "search",
                        principalTable: "hotel_listings",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_hotel_listings_City",
                schema: "search",
                table: "hotel_listings",
                column: "City");

            migrationBuilder.CreateIndex(
                name: "IX_room_type_listings_HotelId",
                schema: "search",
                table: "room_type_listings",
                column: "HotelId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "hotel_stats",
                schema: "search");

            migrationBuilder.DropTable(
                name: "room_availabilities",
                schema: "search");

            migrationBuilder.DropTable(
                name: "room_type_listings",
                schema: "search");

            migrationBuilder.DropTable(
                name: "hotel_listings",
                schema: "search");
        }
    }
}
