using BookingHub.BuildingBlocks.Application.Abstractions.Messaging;
using BookingHub.Modules.Catalog.Contracts.Events;
using Mediator;
using Microsoft.Extensions.Logging;

namespace BookingHub.Modules.Catalog.Application.Events;

public sealed class PublishCatalogIntegrationEventsHandler(
    IEventBus eventBus,
    ILogger<PublishCatalogIntegrationEventsHandler> logger)
    : INotificationHandler<HotelCreatedNotification>,
      INotificationHandler<HotelUpdatedNotification>,
      INotificationHandler<HotelDeletedNotification>,
      INotificationHandler<RoomTypeAddedNotification>,
      INotificationHandler<RoomTypePriceChangedNotification>
{
    public async ValueTask Handle(
        HotelCreatedNotification notification,
        CancellationToken cancellationToken)
    {
        logger.LogInformation(
            "Hotel {HotelId} ({HotelName}) created in {City}",
            notification.HotelId,
            notification.Name,
            notification.City);

        await eventBus.PublishAsync(
            new HotelCreatedIntegrationEvent(
                notification.EventId,
                notification.OccurredAtUtc,
                notification.HotelId,
                notification.Name,
                notification.City,
                notification.Address,
                notification.Stars,
                notification.Description),
            cancellationToken);
    }

    public async ValueTask Handle(
        HotelUpdatedNotification notification,
        CancellationToken cancellationToken)
    {
        logger.LogInformation(
            "Hotel {HotelId} ({HotelName}) updated in {City}",
            notification.HotelId,
            notification.Name,
            notification.City);

        await eventBus.PublishAsync(
            new HotelUpdatedIntegrationEvent(
                notification.EventId,
                notification.OccurredAtUtc,
                notification.HotelId,
                notification.Name,
                notification.City,
                notification.Address,
                notification.Stars,
                notification.Description),
            cancellationToken);
    }

    public async ValueTask Handle(
        HotelDeletedNotification notification,
        CancellationToken cancellationToken)
    {
        logger.LogInformation("Hotel {HotelId} deleted", notification.HotelId);

        await eventBus.PublishAsync(
            new HotelDeletedIntegrationEvent(
                notification.EventId,
                notification.OccurredAtUtc,
                notification.HotelId),
            cancellationToken);
    }

    public async ValueTask Handle(
        RoomTypeAddedNotification notification,
        CancellationToken cancellationToken)
    {
        logger.LogInformation(
            "RoomType {RoomTypeId} ({RoomTypeName}, count={Count}) added to Hotel {HotelId}",
            notification.RoomTypeId,
            notification.RoomTypeName,
            notification.Count,
            notification.HotelId);

        await eventBus.PublishAsync(
            new RoomTypeAddedIntegrationEvent(
                notification.EventId,
                notification.OccurredAtUtc,
                notification.HotelId,
                notification.RoomTypeId,
                notification.RoomTypeName,
                notification.Capacity,
                notification.PricePerNight,
                notification.Currency,
                notification.Count),
            cancellationToken);
    }

    public async ValueTask Handle(
        RoomTypePriceChangedNotification notification,
        CancellationToken cancellationToken)
    {
        logger.LogInformation(
            "RoomType {RoomTypeId} price changed from {OldPrice} to {NewPrice} {Currency} for Hotel {HotelId}",
            notification.RoomTypeId,
            notification.OldPrice,
            notification.NewPrice,
            notification.Currency,
            notification.HotelId);

        await eventBus.PublishAsync(
            new RoomTypePriceChangedIntegrationEvent(
                notification.EventId,
                notification.OccurredAtUtc,
                notification.HotelId,
                notification.RoomTypeId,
                notification.OldPrice,
                notification.NewPrice,
                notification.Currency),
            cancellationToken);
    }
}
