using System.Collections.Concurrent;
using System.Reflection;
using BookingHub.BuildingBlocks.Application.Abstractions.Events;
using BookingHub.BuildingBlocks.Domain.Primitives;
using Mediator;

namespace BookingHub.BuildingBlocks.Application.Events;

/// <summary>
/// Translates domain events into module-owned Mediator notifications using registered
/// <see cref="IDomainEventMapper"/> instances so BuildingBlocks never references any module.
/// </summary>
public sealed class MediatorDomainEventDispatcher(
    IPublisher publisher,
    IEnumerable<IDomainEventMapper> mappers) : IDomainEventDispatcher
{
    private static readonly ConcurrentDictionary<Type, MethodInfo> PublishMethods = new();
    private readonly IReadOnlyList<IDomainEventMapper> _mappers = mappers.ToList();

    public async Task DispatchAsync(
        IEnumerable<IDomainEvent> domainEvents,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(domainEvents);

        foreach (IDomainEvent domainEvent in domainEvents)
        {
            ArgumentNullException.ThrowIfNull(domainEvent);

            INotification notification = Map(domainEvent);
            MethodInfo publishMethod = PublishMethods.GetOrAdd(
                notification.GetType(),
                static notificationType => typeof(MediatorDomainEventDispatcher)
                    .GetMethod(nameof(PublishAsync), BindingFlags.NonPublic | BindingFlags.Static)!
                    .MakeGenericMethod(notificationType));

            object? result = publishMethod.Invoke(null, [publisher, notification, cancellationToken]);
            await (ValueTask)result!;
        }
    }

    private static ValueTask PublishAsync<TNotification>(
        IPublisher publisher,
        TNotification notification,
        CancellationToken cancellationToken)
        where TNotification : INotification =>
        publisher.Publish(notification, cancellationToken);

    private INotification Map(IDomainEvent domainEvent)
    {
        foreach (IDomainEventMapper mapper in _mappers)
        {
            INotification? notification = mapper.TryMap(domainEvent);
            if (notification is not null)
            {
                return notification;
            }
        }

        throw new NotSupportedException(
            $"No Mediator notification mapper is registered for domain event '{domainEvent.GetType().Name}'.");
    }
}
