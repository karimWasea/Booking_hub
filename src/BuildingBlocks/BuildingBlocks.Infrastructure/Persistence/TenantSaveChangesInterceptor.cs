using BookingHub.BuildingBlocks.Application.Abstractions.Security;
using BookingHub.BuildingBlocks.Domain.Primitives;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace BookingHub.BuildingBlocks.Infrastructure.Persistence;

/// <summary>
/// Automatically stamps <see cref="ITenantOwned.TenantId"/> on newly added entities from
/// <see cref="ITenantContext"/> and blocks accidental cross-tenant modifications (T57).
/// </summary>
public sealed class TenantSaveChangesInterceptor(ITenantContext tenantContext) : SaveChangesInterceptor
{
    public override InterceptionResult<int> SavingChanges(
        DbContextEventData eventData,
        InterceptionResult<int> result)
    {
        ApplyTenantOwnership(eventData.Context);
        return base.SavingChanges(eventData, result);
    }

    public override ValueTask<InterceptionResult<int>> SavingChangesAsync(
        DbContextEventData eventData,
        InterceptionResult<int> result,
        CancellationToken cancellationToken = default)
    {
        ApplyTenantOwnership(eventData.Context);
        return base.SavingChangesAsync(eventData, result, cancellationToken);
    }

    private void ApplyTenantOwnership(DbContext? context)
    {
        if (context is null)
        {
            return;
        }

        foreach (EntityEntry<ITenantOwned> entry in context.ChangeTracker.Entries<ITenantOwned>())
        {
            if (entry.State == EntityState.Added)
            {
                if (entry.Entity.TenantId == Guid.Empty)
                {
                    if (!tenantContext.HasTenant)
                    {
                        throw new InvalidOperationException(
                            $"Cannot persist tenant-owned entity '{entry.Entity.GetType().Name}' without an active TenantId.");
                    }

                    entry.Entity.AssignTenant(tenantContext.TenantId!.Value);
                }
            }
            else if (entry.State is EntityState.Modified or EntityState.Deleted)
            {
                if (!tenantContext.IsPlatformAdmin &&
                    tenantContext.HasTenant &&
                    entry.Entity.TenantId != tenantContext.TenantId!.Value)
                {
                    throw new UnauthorizedAccessException(
                        $"Cross-tenant write blocked on '{entry.Entity.GetType().Name}'.");
                }
            }
        }
    }
}
