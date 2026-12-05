namespace BookingHub.BuildingBlocks.Domain.Primitives;

/// <summary>
/// Marker contract for entities owned by a specific travel agency (tenant).
/// Enforced by EF Core global query filters (T57), save interceptors, and PostgreSQL RLS (T58).
/// </summary>
public interface ITenantOwned
{
    Guid TenantId { get; }

    void AssignTenant(Guid tenantId);
}
