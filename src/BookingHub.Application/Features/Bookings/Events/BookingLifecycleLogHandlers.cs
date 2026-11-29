using Mediator;
using Microsoft.Extensions.Logging;

namespace BookingHub.Application.Features.Bookings.Events;

public sealed class BookingCreatedLogHandler(ILogger<BookingCreatedLogHandler> logger)
    : INotificationHandler<BookingCreatedNotification>
{
    public ValueTask Handle(BookingCreatedNotification notification, CancellationToken cancellationToken)
    {
        logger.LogInformation(
            "Booking {BookingId} created for room type {RoomTypeId} ({CheckIn}..{CheckOut}) total {TotalAmount} {Currency}",
            notification.BookingId,
            notification.RoomTypeId,
            notification.CheckIn,
            notification.CheckOut,
            notification.TotalPrice,
            notification.Currency);

        return ValueTask.CompletedTask;
    }
}

public sealed class BookingConfirmedLogHandler(ILogger<BookingConfirmedLogHandler> logger)
    : INotificationHandler<BookingConfirmedNotification>
{
    public ValueTask Handle(BookingConfirmedNotification notification, CancellationToken cancellationToken)
    {
        logger.LogInformation(
            "Booking {BookingId} confirmed for room type {RoomTypeId}",
            notification.BookingId,
            notification.RoomTypeId);

        return ValueTask.CompletedTask;
    }
}

public sealed class BookingCancelledLogHandler(ILogger<BookingCancelledLogHandler> logger)
    : INotificationHandler<BookingCancelledNotification>
{
    public ValueTask Handle(BookingCancelledNotification notification, CancellationToken cancellationToken)
    {
        logger.LogInformation(
            "Booking {BookingId} cancelled for room type {RoomTypeId} with fee {FeeAmount} {Currency}",
            notification.BookingId,
            notification.RoomTypeId,
            notification.CancellationFee,
            notification.Currency);

        return ValueTask.CompletedTask;
    }
}

public sealed class BookingCompletedLogHandler(ILogger<BookingCompletedLogHandler> logger)
    : INotificationHandler<BookingCompletedNotification>
{
    public ValueTask Handle(BookingCompletedNotification notification, CancellationToken cancellationToken)
    {
        logger.LogInformation("Booking {BookingId} completed", notification.BookingId);
        return ValueTask.CompletedTask;
    }
}
