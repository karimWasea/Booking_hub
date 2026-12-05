using BookingHub.BuildingBlocks.Application.Abstractions.Events;
using BookingHub.BuildingBlocks.Infrastructure.Persistence;
using BookingHub.Modules.Tenants.Application.Abstractions;
using BookingHub.Modules.Tenants.Domain.Entities;
using BookingHub.Modules.Tenants.Domain.Identifiers;
using Microsoft.EntityFrameworkCore;

namespace BookingHub.Modules.Tenants.Infrastructure.Data.Repositories;

internal sealed class TenantsUnitOfWork(
    TenantsDbContext dbContext,
    IDomainEventDispatcher domainEventDispatcher)
    : ModuleUnitOfWork<TenantsDbContext>(dbContext, domainEventDispatcher), ITenantsUnitOfWork;

internal sealed class TenantRepository(TenantsDbContext dbContext) : ITenantRepository
{
    public Task<Tenant?> GetByIdAsync(TenantId id, CancellationToken cancellationToken = default) =>
        dbContext.Tenants.FirstOrDefaultAsync(t => t.Id == id, cancellationToken);

    public Task<bool> SlugExistsAsync(string slug, CancellationToken cancellationToken = default) =>
        dbContext.Tenants.AnyAsync(t => t.Slug == slug, cancellationToken);

    public async Task<IReadOnlyList<Tenant>> GetAllAsync(CancellationToken cancellationToken = default) =>
        await dbContext.Tenants
            .AsNoTracking()
            .OrderBy(t => t.Name)
            .ToListAsync(cancellationToken);

    public async Task AddAsync(Tenant tenant, CancellationToken cancellationToken = default) =>
        await dbContext.Tenants.AddAsync(tenant, cancellationToken);
}

internal sealed class TenantMembershipRepository(TenantsDbContext dbContext) : ITenantMembershipRepository
{
    public Task<bool> ExistsAsync(Guid tenantId, string email, CancellationToken cancellationToken = default) =>
        dbContext.Memberships.AnyAsync(m => m.TenantId == tenantId && m.Email == email, cancellationToken);

    public async Task<IReadOnlyList<TenantMembership>> GetByTenantAsync(
        Guid tenantId,
        CancellationToken cancellationToken = default) =>
        await dbContext.Memberships
            .AsNoTracking()
            .Where(m => m.TenantId == tenantId)
            .OrderByDescending(m => m.InvitedAtUtc)
            .ToListAsync(cancellationToken);

    public async Task AddAsync(TenantMembership membership, CancellationToken cancellationToken = default) =>
        await dbContext.Memberships.AddAsync(membership, cancellationToken);
}
