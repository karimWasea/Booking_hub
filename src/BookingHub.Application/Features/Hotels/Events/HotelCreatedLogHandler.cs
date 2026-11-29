using Mediator;
using Microsoft.Extensions.Logging;

namespace BookingHub.Application.Features.Hotels.Events;

public sealed class HotelCreatedLogHandler(ILogger<HotelCreatedLogHandler> logger)
    : INotificationHandler<HotelCreatedNotification>
{
    public ValueTask Handle(HotelCreatedNotification notification, CancellationToken cancellationToken)
    {
        logger.LogInformation(
            "Hotel {HotelId} created: {HotelName} in {City}",
            notification.HotelId,
            notification.Name,
            notification.City);

        return ValueTask.CompletedTask;
    }
}

public sealed class RoomTypeAddedLogHandler(ILogger<RoomTypeAddedLogHandler> logger)
    : INotificationHandler<RoomTypeAddedNotification>
{
    public ValueTask Handle(RoomTypeAddedNotification notification, CancellationToken cancellationToken)
    {
        logger.LogInformation(
            "Room type {RoomTypeId} ({RoomTypeName}, count {RoomCount}) added to hotel {HotelId}",
            notification.RoomTypeId,
            notification.RoomTypeName,
            notification.Count,
            notification.HotelId);

        return ValueTask.CompletedTask;
    }
}

public sealed class RoomTypePriceChangedLogHandler(ILogger<RoomTypePriceChangedLogHandler> logger)
    : INotificationHandler<RoomTypePriceChangedNotification>
{
    public ValueTask Handle(RoomTypePriceChangedNotification notification, CancellationToken cancellationToken)
    {
        logger.LogInformation(
            "Room type {RoomTypeId} in hotel {HotelId} price changed from {OldPrice} {OldCurrency} to {NewPrice} {NewCurrency}",
            notification.RoomTypeId,
            notification.HotelId,
            notification.OldPrice,
            notification.OldCurrency,
            notification.NewPrice,
            notification.NewCurrency);

        return ValueTask.CompletedTask;
    }
}
