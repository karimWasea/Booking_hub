using BookingHub.BuildingBlocks.Application.Abstractions.Events;
using BookingHub.BuildingBlocks.Application.Abstractions.Messaging;
using BookingHub.BuildingBlocks.Domain.Primitives;
using BookingHub.Modules.Tenants.Contracts;
using BookingHub.Modules.Tenants.Domain.Events;
using Mediator;
using Microsoft.Extensions.Logging;

namespace BookingHub.Modules.Tenants.Application.Events;

public sealed record TenantCreatedNotification(TenantCreatedDomainEvent DomainEvent) : INotification;

public sealed record TenantSettingsUpdatedNotification(TenantSettingsUpdatedDomainEvent DomainEvent) : INotification;

public sealed class TenantsDomainEventMapper : IDomainEventMapper
{
    public INotification? TryMap(IDomainEvent domainEvent) => domainEvent switch
    {
        TenantCreatedDomainEvent e => new TenantCreatedNotification(e),
        TenantSettingsUpdatedDomainEvent e => new TenantSettingsUpdatedNotification(e),
        _ => null
    };
}

public sealed class PublishTenantsIntegrationEventsHandler(
    IEventBus eventBus,
    ILogger<PublishTenantsIntegrationEventsHandler> logger)
    : INotificationHandler<TenantCreatedNotification>,
      INotificationHandler<TenantSettingsUpdatedNotification>
{
    public async ValueTask Handle(
        TenantCreatedNotification notification,
        CancellationToken cancellationToken)
    {
        TenantCreatedDomainEvent e = notification.DomainEvent;
        logger.LogInformation("Tenant {TenantId} ({Slug}, plan={Plan}) onboarded", e.TenantId.Value, e.Slug, e.Plan);

        await eventBus.PublishAsync(
            new TenantCreatedIntegrationEvent(
                Guid.CreateVersion7(),
                e.OccurredAtUtc,
                e.TenantId.Value,
                e.Name,
                e.Slug,
                e.Plan),
            cancellationToken);
    }

    public async ValueTask Handle(
        TenantSettingsUpdatedNotification notification,
        CancellationToken cancellationToken)
    {
        TenantSettingsUpdatedDomainEvent e = notification.DomainEvent;
        logger.LogInformation(
            "Tenant {TenantId} settings updated (currency={Currency}, markup={MarkupPercent}%)",
            e.TenantId.Value,
            e.Currency,
            e.MarkupPercent);

        await eventBus.PublishAsync(
            new TenantSettingsUpdatedIntegrationEvent(
                Guid.CreateVersion7(),
                e.OccurredAtUtc,
                e.TenantId.Value,
                e.Currency,
                e.MarkupPercent),
            cancellationToken);
    }
}
