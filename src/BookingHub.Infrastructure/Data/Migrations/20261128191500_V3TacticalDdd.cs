using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BookingHub.Infrastructure.Data.Migrations
{
    /// <inheritdoc />
    public partial class V3TacticalDdd : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_bookings_RoomTypeId_CheckIn_CheckOut",
                table: "bookings");

            migrationBuilder.AddColumn<string>(
                name: "Currency",
                table: "room_types",
                type: "character varying(3)",
                maxLength: 3,
                nullable: false,
                defaultValue: "USD");

            migrationBuilder.AddColumn<decimal>(
                name: "CancellationFee",
                table: "bookings",
                type: "numeric(18,2)",
                precision: 18,
                scale: 2,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "CancellationFeeCurrency",
                table: "bookings",
                type: "character varying(3)",
                maxLength: 3,
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "CompletedAtUtc",
                table: "bookings",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "ConfirmedAtUtc",
                table: "bookings",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Currency",
                table: "bookings",
                type: "character varying(3)",
                maxLength: 3,
                nullable: false,
                defaultValue: "USD");

            migrationBuilder.AddColumn<decimal>(
                name: "PricePerNightAmount",
                table: "bookings",
                type: "numeric(18,2)",
                precision: 18,
                scale: 2,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<string>(
                name: "PricePerNightCurrency",
                table: "bookings",
                type: "character varying(3)",
                maxLength: 3,
                nullable: false,
                defaultValue: "USD");

            migrationBuilder.CreateTable(
                name: "room_inventories",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    RoomTypeId = table.Column<Guid>(type: "uuid", nullable: false),
                    Date = table.Column<DateOnly>(type: "date", nullable: false),
                    TotalCount = table.Column<int>(type: "integer", nullable: false),
                    ReservedCount = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_room_inventories", x => x.Id);
                    table.CheckConstraint("CK_room_inventories_bounds", "\"ReservedCount\" <= \"TotalCount\"");
                    table.CheckConstraint("CK_room_inventories_reserved", "\"ReservedCount\" >= 0");
                    table.CheckConstraint("CK_room_inventories_total", "\"TotalCount\" >= 0");
                    table.ForeignKey(
                        name: "FK_room_inventories_room_types_RoomTypeId",
                        column: x => x.RoomTypeId,
                        principalTable: "room_types",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_bookings_CheckIn_CheckOut",
                table: "bookings",
                columns: new[] { "CheckIn", "CheckOut" });

            migrationBuilder.CreateIndex(
                name: "IX_bookings_RoomTypeId",
                table: "bookings",
                column: "RoomTypeId");

            migrationBuilder.CreateIndex(
                name: "IX_room_inventories_RoomTypeId_Date",
                table: "room_inventories",
                columns: new[] { "RoomTypeId", "Date" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "room_inventories");

            migrationBuilder.DropIndex(
                name: "IX_bookings_CheckIn_CheckOut",
                table: "bookings");

            migrationBuilder.DropIndex(
                name: "IX_bookings_RoomTypeId",
                table: "bookings");

            migrationBuilder.DropColumn(
                name: "Currency",
                table: "room_types");

            migrationBuilder.DropColumn(
                name: "CancellationFee",
                table: "bookings");

            migrationBuilder.DropColumn(
                name: "CancellationFeeCurrency",
                table: "bookings");

            migrationBuilder.DropColumn(
                name: "CompletedAtUtc",
                table: "bookings");

            migrationBuilder.DropColumn(
                name: "ConfirmedAtUtc",
                table: "bookings");

            migrationBuilder.DropColumn(
                name: "Currency",
                table: "bookings");

            migrationBuilder.DropColumn(
                name: "PricePerNightAmount",
                table: "bookings");

            migrationBuilder.DropColumn(
                name: "PricePerNightCurrency",
                table: "bookings");

            migrationBuilder.CreateIndex(
                name: "IX_bookings_RoomTypeId_CheckIn_CheckOut",
                table: "bookings",
                columns: new[] { "RoomTypeId", "CheckIn", "CheckOut" });
        }
    }
}
