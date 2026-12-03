using Mediator;

namespace BookingHub.BuildingBlocks.Application.Abstractions.Messaging;

/// <summary>
/// Marker for a write command belonging to a specific module so the transaction
/// pipeline behavior opens a transaction on that module's unit of work.
/// </summary>
public interface IModuleCommand : IBaseCommand
{
    string ModuleName { get; }
}

/// <summary>
/// Immutable event contract published across module boundaries via <see cref="IEventBus"/>.
/// Integration events always live in a module's *.Contracts assembly.
/// </summary>
public interface IIntegrationEvent
{
    Guid EventId { get; }

    DateTimeOffset OccurredAtUtc { get; }
}

public interface IIntegrationEventHandler<in TIntegrationEvent>
    where TIntegrationEvent : IIntegrationEvent
{
    Task HandleAsync(TIntegrationEvent integrationEvent, CancellationToken cancellationToken = default);
}

/// <summary>
/// Cross-module event bus abstraction. Backed by an in-process dispatcher in V5
/// and swappable for RabbitMQ + Outbox/Inbox in V7 without changing module code.
/// </summary>
public interface IEventBus
{
    Task PublishAsync<TIntegrationEvent>(
        TIntegrationEvent integrationEvent,
        CancellationToken cancellationToken = default)
        where TIntegrationEvent : IIntegrationEvent;
}
