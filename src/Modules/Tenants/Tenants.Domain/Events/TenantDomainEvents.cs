using BookingHub.BuildingBlocks.Domain.Primitives;
using BookingHub.Modules.Tenants.Domain.Identifiers;

namespace BookingHub.Modules.Tenants.Domain.Events;

public sealed record TenantCreatedDomainEvent(
    Guid EventId,
    TenantId TenantId,
    string Name,
    string Slug,
    string Plan,
    DateTimeOffset OccurredAtUtc) : IDomainEvent;

public sealed record TenantSettingsUpdatedDomainEvent(
    Guid EventId,
    TenantId TenantId,
    string Currency,
    decimal MarkupPercent,
    DateTimeOffset OccurredAtUtc) : IDomainEvent;
