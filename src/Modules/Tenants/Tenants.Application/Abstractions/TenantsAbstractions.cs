using BookingHub.BuildingBlocks.Application.Abstractions.Persistence;
using BookingHub.Modules.Tenants.Domain.Entities;
using BookingHub.Modules.Tenants.Domain.Identifiers;

namespace BookingHub.Modules.Tenants.Application.Abstractions;

public static class TenantsModuleConstants
{
    public const string ModuleName = "Tenants";

    public static string TenantSettingsCacheKey(Guid tenantId) => $"tenant:settings:{tenantId:N}";
}

public interface ITenantsUnitOfWork : IUnitOfWork;

public interface ITenantRepository
{
    Task<Tenant?> GetByIdAsync(TenantId id, CancellationToken cancellationToken = default);
    Task<bool> SlugExistsAsync(string slug, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<Tenant>> GetAllAsync(CancellationToken cancellationToken = default);
    Task AddAsync(Tenant tenant, CancellationToken cancellationToken = default);
}

public interface ITenantMembershipRepository
{
    Task<bool> ExistsAsync(Guid tenantId, string email, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<TenantMembership>> GetByTenantAsync(Guid tenantId, CancellationToken cancellationToken = default);
    Task AddAsync(TenantMembership membership, CancellationToken cancellationToken = default);
}

/// <summary>
/// Port for inviting agency users via the Keycloak Admin REST API (T55).
/// </summary>
public interface IKeycloakAdminClient
{
    Task<string> CreateAndInviteUserAsync(
        Guid tenantId,
        string email,
        string firstName,
        string lastName,
        string role,
        CancellationToken cancellationToken = default);
}
