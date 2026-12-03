using BookingHub.BuildingBlocks.Application.Abstractions.Messaging;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace BookingHub.BuildingBlocks.Infrastructure.Messaging;

/// <summary>
/// V5 in-process integration event bus. Dispatches published integration events
/// to all registered <see cref="IIntegrationEventHandler{TIntegrationEvent}"/>
/// implementations in the current scope. Replaced by RabbitMQ + Outbox/Inbox in V7.
/// </summary>
public sealed class InMemoryEventBus(
    IServiceProvider serviceProvider,
    ILogger<InMemoryEventBus> logger) : IEventBus
{
    public async Task PublishAsync<TIntegrationEvent>(
        TIntegrationEvent integrationEvent,
        CancellationToken cancellationToken = default)
        where TIntegrationEvent : IIntegrationEvent
    {
        ArgumentNullException.ThrowIfNull(integrationEvent);

        IEnumerable<IIntegrationEventHandler<TIntegrationEvent>> handlers =
            serviceProvider.GetServices<IIntegrationEventHandler<TIntegrationEvent>>();

        string eventName = typeof(TIntegrationEvent).Name;

        foreach (IIntegrationEventHandler<TIntegrationEvent> handler in handlers)
        {
            logger.LogDebug(
                "Dispatching integration event {EventName} ({EventId}) to {HandlerName}",
                eventName,
                integrationEvent.EventId,
                handler.GetType().Name);

            await handler.HandleAsync(integrationEvent, cancellationToken);
        }
    }
}
