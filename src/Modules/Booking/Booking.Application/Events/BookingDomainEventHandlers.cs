using BookingHub.BuildingBlocks.Application.Abstractions.Events;
using BookingHub.BuildingBlocks.Application.Abstractions.Messaging;
using BookingHub.BuildingBlocks.Domain.Primitives;
using BookingHub.Modules.Booking.Contracts.Events;
using BookingHub.Modules.Booking.Domain.Events;
using Mediator;
using Microsoft.Extensions.Logging;

namespace BookingHub.Modules.Booking.Application.Events;

public sealed record BookingCreatedNotification(
    Guid EventId,
    DateTimeOffset OccurredAtUtc,
    Guid BookingId,
    Guid HotelId,
    string HotelName,
    string HotelCity,
    Guid RoomTypeId,
    string RoomTypeName,
    string GuestName,
    string GuestEmail,
    DateOnly CheckIn,
    DateOnly CheckOut,
    decimal TotalPrice,
    string Currency) : INotification;

public sealed record BookingConfirmedNotification(
    Guid EventId,
    DateTimeOffset OccurredAtUtc,
    Guid BookingId,
    Guid HotelId,
    Guid RoomTypeId) : INotification;

public sealed record BookingCancelledNotification(
    Guid EventId,
    DateTimeOffset OccurredAtUtc,
    Guid BookingId,
    Guid HotelId,
    string HotelName,
    Guid RoomTypeId,
    string RoomTypeName,
    string GuestName,
    string GuestEmail,
    DateOnly CheckIn,
    DateOnly CheckOut,
    decimal CancellationFee,
    string Currency) : INotification;

public sealed record BookingCompletedNotification(
    Guid EventId,
    DateTimeOffset OccurredAtUtc,
    Guid BookingId,
    Guid HotelId) : INotification;

public sealed class BookingDomainEventMapper : IDomainEventMapper
{
    public INotification? TryMap(IDomainEvent domainEvent) =>
        domainEvent switch
        {
            BookingCreatedDomainEvent e => new BookingCreatedNotification(
                e.EventId,
                e.OccurredAtUtc,
                e.BookingId.Value,
                e.HotelId.Value,
                e.HotelName,
                e.HotelCity,
                e.RoomTypeId.Value,
                e.RoomTypeName,
                e.GuestName,
                e.GuestEmail.Value,
                e.Stay.CheckIn,
                e.Stay.CheckOut,
                e.TotalPrice.Amount,
                e.TotalPrice.Currency),

            BookingConfirmedDomainEvent e => new BookingConfirmedNotification(
                e.EventId,
                e.OccurredAtUtc,
                e.BookingId.Value,
                e.HotelId.Value,
                e.RoomTypeId.Value),

            BookingCancelledDomainEvent e => new BookingCancelledNotification(
                e.EventId,
                e.OccurredAtUtc,
                e.BookingId.Value,
                e.HotelId.Value,
                e.HotelName,
                e.RoomTypeId.Value,
                e.RoomTypeName,
                e.GuestName,
                e.GuestEmail.Value,
                e.Stay.CheckIn,
                e.Stay.CheckOut,
                e.CancellationFee.Amount,
                e.CancellationFee.Currency),

            BookingCompletedDomainEvent e => new BookingCompletedNotification(
                e.EventId,
                e.OccurredAtUtc,
                e.BookingId.Value,
                e.HotelId.Value),

            _ => null
        };
}

public sealed class PublishBookingIntegrationEventsHandler(
    IEventBus eventBus,
    ILogger<PublishBookingIntegrationEventsHandler> logger)
    : INotificationHandler<BookingCreatedNotification>,
      INotificationHandler<BookingConfirmedNotification>,
      INotificationHandler<BookingCancelledNotification>,
      INotificationHandler<BookingCompletedNotification>
{
    public async ValueTask Handle(
        BookingCreatedNotification notification,
        CancellationToken cancellationToken)
    {
        logger.LogInformation(
            "Booking {BookingId} created for RoomType {RoomTypeId} ({CheckIn:yyyy-MM-dd} to {CheckOut:yyyy-MM-dd}) total {TotalPrice} {Currency}",
            notification.BookingId,
            notification.RoomTypeId,
            notification.CheckIn,
            notification.CheckOut,
            notification.TotalPrice,
            notification.Currency);

        await eventBus.PublishAsync(
            new BookingCreatedIntegrationEvent(
                notification.EventId,
                notification.OccurredAtUtc,
                notification.BookingId,
                notification.HotelId,
                notification.HotelName,
                notification.HotelCity,
                notification.RoomTypeId,
                notification.RoomTypeName,
                notification.GuestName,
                notification.GuestEmail,
                notification.CheckIn,
                notification.CheckOut,
                notification.TotalPrice,
                notification.Currency),
            cancellationToken);
    }

    public async ValueTask Handle(
        BookingConfirmedNotification notification,
        CancellationToken cancellationToken)
    {
        logger.LogInformation(
            "Booking {BookingId} confirmed for RoomType {RoomTypeId}",
            notification.BookingId,
            notification.RoomTypeId);

        await eventBus.PublishAsync(
            new BookingConfirmedIntegrationEvent(
                notification.EventId,
                notification.OccurredAtUtc,
                notification.BookingId,
                notification.HotelId,
                notification.RoomTypeId),
            cancellationToken);
    }

    public async ValueTask Handle(
        BookingCancelledNotification notification,
        CancellationToken cancellationToken)
    {
        logger.LogInformation(
            "Booking {BookingId} cancelled for RoomType {RoomTypeId} with fee {CancellationFee} {Currency}",
            notification.BookingId,
            notification.RoomTypeId,
            notification.CancellationFee,
            notification.Currency);

        await eventBus.PublishAsync(
            new BookingCancelledIntegrationEvent(
                notification.EventId,
                notification.OccurredAtUtc,
                notification.BookingId,
                notification.HotelId,
                notification.HotelName,
                notification.RoomTypeId,
                notification.RoomTypeName,
                notification.GuestName,
                notification.GuestEmail,
                notification.CheckIn,
                notification.CheckOut,
                notification.CancellationFee,
                notification.Currency),
            cancellationToken);
    }

    public async ValueTask Handle(
        BookingCompletedNotification notification,
        CancellationToken cancellationToken)
    {
        logger.LogInformation("Booking {BookingId} completed", notification.BookingId);

        await eventBus.PublishAsync(
            new BookingCompletedIntegrationEvent(
                notification.EventId,
                notification.OccurredAtUtc,
                notification.BookingId,
                notification.HotelId),
            cancellationToken);
    }
}
