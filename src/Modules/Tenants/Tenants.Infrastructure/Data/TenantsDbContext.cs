using BookingHub.BuildingBlocks.Application.Abstractions.Security;
using BookingHub.Modules.Tenants.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace BookingHub.Modules.Tenants.Infrastructure.Data;

public sealed class TenantsDbContext(
    DbContextOptions<TenantsDbContext> options,
    ITenantContext tenantContext) : DbContext(options)
{
    public const string SchemaName = "tenants";

    private readonly ITenantContext _tenantContext = tenantContext;

    public DbSet<Tenant> Tenants => Set<Tenant>();
    public DbSet<TenantMembership> Memberships => Set<TenantMembership>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);
        modelBuilder.HasDefaultSchema(SchemaName);
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(TenantsDbContext).Assembly);

        // T57: Global query filter on tenant-owned memberships.
        modelBuilder.Entity<TenantMembership>()
            .HasQueryFilter(m => !_tenantContext.HasTenant || m.TenantId == _tenantContext.TenantId!.Value);
    }
}
