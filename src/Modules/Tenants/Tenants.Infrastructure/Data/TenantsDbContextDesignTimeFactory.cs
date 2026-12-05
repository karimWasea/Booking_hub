using BookingHub.BuildingBlocks.Application.Abstractions.Security;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using Microsoft.EntityFrameworkCore.Migrations;

namespace BookingHub.Modules.Tenants.Infrastructure.Data;

public sealed class TenantsDbContextDesignTimeFactory : IDesignTimeDbContextFactory<TenantsDbContext>
{
    public TenantsDbContext CreateDbContext(string[] args)
    {
        string connectionString =
            Environment.GetEnvironmentVariable("ConnectionStrings__DefaultConnection")
            ?? "Host=localhost;Port=5432;Database=bookinghub;Username=postgres;Password=postgres";

        DbContextOptionsBuilder<TenantsDbContext> optionsBuilder = new();
        optionsBuilder.UseNpgsql(
            connectionString,
            npgsqlOptions => npgsqlOptions.MigrationsHistoryTable(
                HistoryRepository.DefaultTableName,
                TenantsDbContext.SchemaName));

        return new TenantsDbContext(optionsBuilder.Options, new TenantContext());
    }
}
