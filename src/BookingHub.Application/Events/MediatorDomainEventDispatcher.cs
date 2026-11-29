using System.Collections.Concurrent;
using System.Reflection;
using BookingHub.Application.Abstractions.Events;
using BookingHub.Application.Features.Bookings.Events;
using BookingHub.Application.Features.Hotels.Events;
using BookingHub.Domain.Events;
using BookingHub.Domain.Primitives;
using Mediator;

namespace BookingHub.Application.Events;

/// <summary>
/// Translates domain events into Mediator notifications. The unit of work calls this
/// only after SaveChanges (no transaction) or after Commit (transaction), so handlers
/// always observe committed data.
/// </summary>
public sealed class MediatorDomainEventDispatcher(IPublisher publisher) : IDomainEventDispatcher
{
    private static readonly ConcurrentDictionary<Type, MethodInfo> PublishMethods = new();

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

    private static INotification Map(IDomainEvent domainEvent) =>
        domainEvent switch
        {
            BookingCreatedDomainEvent created => new BookingCreatedNotification(
                created.BookingId.Value,
                created.RoomTypeId.Value,
                created.Stay.CheckIn,
                created.Stay.CheckOut,
                created.TotalPrice.Amount,
                created.TotalPrice.Currency,
                created.OccurredAtUtc),

            BookingConfirmedDomainEvent confirmed => new BookingConfirmedNotification(
                confirmed.BookingId.Value,
                confirmed.RoomTypeId.Value,
                confirmed.OccurredAtUtc),

            BookingCancelledDomainEvent cancelled => new BookingCancelledNotification(
                cancelled.BookingId.Value,
                cancelled.RoomTypeId.Value,
                cancelled.CancellationFee.Amount,
                cancelled.CancellationFee.Currency,
                cancelled.OccurredAtUtc),

            BookingCompletedDomainEvent completed => new BookingCompletedNotification(
                completed.BookingId.Value,
                completed.OccurredAtUtc),

            HotelCreatedDomainEvent hotelCreated => new HotelCreatedNotification(
                hotelCreated.HotelId.Value,
                hotelCreated.Name,
                hotelCreated.City,
                hotelCreated.OccurredAtUtc),

            RoomTypeAddedDomainEvent roomTypeAdded => new RoomTypeAddedNotification(
                roomTypeAdded.HotelId.Value,
                roomTypeAdded.RoomTypeId.Value,
                roomTypeAdded.RoomTypeName,
                roomTypeAdded.Count,
                roomTypeAdded.OccurredAtUtc),

            RoomTypePriceChangedDomainEvent priceChanged => new RoomTypePriceChangedNotification(
                priceChanged.HotelId.Value,
                priceChanged.RoomTypeId.Value,
                priceChanged.OldPrice.Amount,
                priceChanged.OldPrice.Currency,
                priceChanged.NewPrice.Amount,
                priceChanged.NewPrice.Currency,
                priceChanged.OccurredAtUtc),

            _ => throw new NotSupportedException(
                $"No Mediator notification is mapped for domain event '{domainEvent.GetType().Name}'.")
        };
}
