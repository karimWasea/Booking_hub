using BookingHub.BuildingBlocks.Domain.Primitives;
using BookingHub.BuildingBlocks.Infrastructure.Persistence;
using BookingHub.Modules.Tenants.Domain.Entities;
using BookingHub.Modules.Tenants.Domain.Identifiers;
using Microsoft.EntityFrameworkCore;

namespace BookingHub.Modules.Tenants.Infrastructure.Data;

/// <summary>
/// Seeds the default demo travel agency ("Nile Travel") matching the pre-configured
/// <c>tenant_id</c> attribute in <c>infra/keycloak/realm.json</c>.
/// </summary>
public sealed class TenantsDataSeeder(TenantsDbContext dbContext) : IModuleDataSeeder
{
    public static readonly Guid DefaultDemoTenantId = Guid.Parse("01950000-0000-7000-9000-000000000001");

    public int Order => 5;

    public async Task SeedAsync(CancellationToken cancellationToken = default)
    {
        if (await dbContext.Tenants.AnyAsync(cancellationToken))
        {
            return;
        }

        Result<Tenant> result = Tenant.Create(
            "Nile Travel Agency",
            "nile-travel",
            TenantPlan.Enterprise,
            DateTimeOffset.UtcNow,
            TenantId.From(DefaultDemoTenantId));

        if (result.IsFailure)
        {
            throw new InvalidOperationException($"Failed to seed default tenant: {result.Error!.Message}");
        }

        Tenant tenant = result.Value!;
        tenant.UpdateSettings("USD", 10m, "en", ["direct"], DateTimeOffset.UtcNow);
        tenant.ClearDomainEvents();

        dbContext.Tenants.Add(tenant);
        await dbContext.SaveChangesAsync(cancellationToken);
    }
}
