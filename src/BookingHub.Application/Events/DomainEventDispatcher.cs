using System.Collections.Concurrent;
using System.Reflection;
using BookingHub.Application.Abstractions.Events;
using BookingHub.Domain.Primitives;

namespace BookingHub.Application.Events;

public sealed class DomainEventDispatcher(IServiceProvider serviceProvider) : IDomainEventDispatcher
{
    private static readonly ConcurrentDictionary<Type, Func<IServiceProvider, IDomainEvent, CancellationToken, Task>>
        Dispatchers = new();

    private static readonly MethodInfo DispatchTypedMethod = typeof(DomainEventDispatcher)
        .GetMethod(nameof(DispatchTypedAsync), BindingFlags.NonPublic | BindingFlags.Static)!;

    public async Task DispatchAsync(
        IEnumerable<IDomainEvent> domainEvents,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(domainEvents);

        foreach (IDomainEvent domainEvent in domainEvents)
        {
            ArgumentNullException.ThrowIfNull(domainEvent);

            Func<IServiceProvider, IDomainEvent, CancellationToken, Task> dispatcher =
                Dispatchers.GetOrAdd(domainEvent.GetType(), CreateDispatcher);

            await dispatcher(serviceProvider, domainEvent, cancellationToken);
        }
    }

    private static Func<IServiceProvider, IDomainEvent, CancellationToken, Task> CreateDispatcher(Type eventType)
    {
        MethodInfo closedMethod = DispatchTypedMethod.MakeGenericMethod(eventType);
        return closedMethod.CreateDelegate<Func<IServiceProvider, IDomainEvent, CancellationToken, Task>>();
    }

    private static async Task DispatchTypedAsync<TEvent>(
        IServiceProvider serviceProvider,
        IDomainEvent domainEvent,
        CancellationToken cancellationToken)
        where TEvent : IDomainEvent
    {
        object? resolved = serviceProvider.GetService(typeof(IEnumerable<IDomainEventHandler<TEvent>>));
        if (resolved is not IEnumerable<IDomainEventHandler<TEvent>> handlers)
        {
            return;
        }

        foreach (IDomainEventHandler<TEvent> handler in handlers)
        {
            await handler.HandleAsync((TEvent)domainEvent, cancellationToken);
        }
    }
}
