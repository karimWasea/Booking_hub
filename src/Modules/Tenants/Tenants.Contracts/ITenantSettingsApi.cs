using BookingHub.BuildingBlocks.Application.Abstractions.Messaging;

namespace BookingHub.Modules.Tenants.Contracts;

/// <summary>
/// Public contract exposed by the Tenants module so Search and other modules can read
/// per-tenant commercial settings (currency, markup %, enabled providers) without touching
/// the <c>tenants</c> schema directly (T59).
/// </summary>
public interface ITenantSettingsApi
{
    Task<TenantSettingsDto?> GetSettingsAsync(Guid tenantId, CancellationToken cancellationToken = default);
}

public sealed record TenantSettingsDto(
    Guid TenantId,
    string Currency,
    decimal MarkupPercent,
    string Language,
    IReadOnlyList<string> EnabledProviders);

public sealed record TenantResponse(
    Guid Id,
    string Name,
    string Slug,
    string Status,
    string Plan,
    TenantSettingsDto Settings,
    DateTimeOffset CreatedAtUtc);

public sealed record CreateTenantRequest(
    string Name,
    string Slug,
    string Plan = "Starter");

public sealed record InviteMemberRequest(
    string Email,
    string FirstName,
    string LastName,
    string Role = "agent");

public sealed record TenantMembershipResponse(
    Guid Id,
    Guid TenantId,
    string KeycloakUserId,
    string Email,
    string Role,
    string Status,
    DateTimeOffset InvitedAtUtc);

public sealed record UpdateTenantSettingsRequest(
    string Currency,
    decimal MarkupPercent,
    string Language,
    IReadOnlyList<string> EnabledProviders);

public sealed record TenantCreatedIntegrationEvent(
    Guid EventId,
    DateTimeOffset OccurredAtUtc,
    Guid TenantId,
    string Name,
    string Slug,
    string Plan) : IIntegrationEvent;

public sealed record TenantSettingsUpdatedIntegrationEvent(
    Guid EventId,
    DateTimeOffset OccurredAtUtc,
    Guid TenantId,
    string Currency,
    decimal MarkupPercent) : IIntegrationEvent;
