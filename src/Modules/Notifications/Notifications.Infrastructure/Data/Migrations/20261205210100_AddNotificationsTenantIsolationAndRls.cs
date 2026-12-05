using System;
using BookingHub.Modules.Notifications.Infrastructure.Data;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BookingHub.Modules.Notifications.Infrastructure.Data.Migrations;

[DbContext(typeof(NotificationsDbContext))]
[Migration("20261205210100_AddNotificationsTenantIsolationAndRls")]
public sealed class AddNotificationsTenantIsolationAndRls : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<Guid>(
            name: "TenantId",
            schema: "notifications",
            table: "deliveries",
            type: "uuid",
            nullable: false,
            defaultValue: new Guid("01950000-0000-7000-9000-000000000001"));

        migrationBuilder.CreateIndex(
            name: "IX_deliveries_TenantId",
            schema: "notifications",
            table: "deliveries",
            column: "TenantId");

        // T58: PostgreSQL Row-Level Security on notifications.deliveries
        migrationBuilder.Sql("""
            ALTER TABLE notifications.deliveries ENABLE ROW LEVEL SECURITY;
            ALTER TABLE notifications.deliveries FORCE ROW LEVEL SECURITY;
            CREATE POLICY deliveries_tenant_isolation ON notifications.deliveries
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
            DROP POLICY IF EXISTS deliveries_tenant_isolation ON notifications.deliveries;
            ALTER TABLE notifications.deliveries DISABLE ROW LEVEL SECURITY;
            """);

        migrationBuilder.DropIndex(
            name: "IX_deliveries_TenantId",
            schema: "notifications",
            table: "deliveries");

        migrationBuilder.DropColumn(
            name: "TenantId",
            schema: "notifications",
            table: "deliveries");
    }
}
