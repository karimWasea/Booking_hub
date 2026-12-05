using System;
using BookingHub.Modules.Booking.Infrastructure.Data;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BookingHub.Modules.Booking.Infrastructure.Data.Migrations;

[DbContext(typeof(BookingDbContext))]
[Migration("20261205210000_AddBookingTenantIsolationAndRls")]
public sealed class AddBookingTenantIsolationAndRls : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<Guid>(
            name: "TenantId",
            schema: "booking",
            table: "bookings",
            type: "uuid",
            nullable: false,
            defaultValue: new Guid("01950000-0000-7000-9000-000000000001"));

        migrationBuilder.CreateIndex(
            name: "IX_bookings_TenantId",
            schema: "booking",
            table: "bookings",
            column: "TenantId");

        // T58: PostgreSQL Row-Level Security on booking.bookings
        migrationBuilder.Sql("""
            ALTER TABLE booking.bookings ENABLE ROW LEVEL SECURITY;
            ALTER TABLE booking.bookings FORCE ROW LEVEL SECURITY;
            CREATE POLICY bookings_tenant_isolation ON booking.bookings
                USING (
                    current_setting('app.bypass_rls', true) = 'true'
                    OR "TenantId"::text = current_setting('app.tenant_id', true)
                )
                WITH CHECK (
                    current_setting('app.bypass_rls', true) = 'true'
                    OR "TenantId"::text = current_setting('app.tenant_id', true)
                );
            """);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("""
            DROP POLICY IF EXISTS bookings_tenant_isolation ON booking.bookings;
            ALTER TABLE booking.bookings DISABLE ROW LEVEL SECURITY;
            """);

        migrationBuilder.DropIndex(
            name: "IX_bookings_TenantId",
            schema: "booking",
            table: "bookings");

        migrationBuilder.DropColumn(
            name: "TenantId",
            schema: "booking",
            table: "bookings");
    }
}
