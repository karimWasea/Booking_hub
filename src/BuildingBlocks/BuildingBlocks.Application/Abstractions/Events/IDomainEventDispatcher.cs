using BookingHub.BuildingBlocks.Domain.Primitives;
using Mediator;

namespace BookingHub.BuildingBlocks.Application.Abstractions.Events;

public interface IDomainEventDispatcher
{
    Task DispatchAsync(
        IEnumerable<IDomainEvent> domainEvents,
        CancellationToken cancellationToken = default);
}

public interface IDomainEventMapper
{
    INotification? TryMap(IDomainEvent domainEvent);
}
