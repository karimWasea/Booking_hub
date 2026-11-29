using BookingHub.Application.Abstractions.Persistence;
using BookingHub.Application.Abstractions.Read;
using Mediator;
using Microsoft.Extensions.Logging;

namespace BookingHub.Application.Features.Bookings.Events;

/// <summary>
/// T38: keeps the denormalized HotelStats read table in sync with new bookings.
/// </summary>
public sealed class UpdateHotelStatsHandler(
    IBookingReadRepository bookings,
    IHotelStatsStore hotelStats,
    ILogger<UpdateHotelStatsHandler> logger) : INotificationHandler<BookingCreatedNotification>
{
    public async ValueTask Handle(
        BookingCreatedNotification notification,
        CancellationToken cancellationToken)
    {
        try
        {
            BookingNotificationData? booking =
                await bookings.GetNotificationDataAsync(notification.BookingId, cancellationToken);

            if (booking is null)
            {
                logger.LogWarning(
                    "Cannot update hotel stats: booking {BookingId} was not found",
                    notification.BookingId);
                return;
            }

            await hotelStats.IncrementAsync(
                booking.HotelId,
                booking.HotelName,
                booking.HotelCity,
                booking.TotalPrice,
                booking.Currency,
                notification.OccurredAtUtc,
                cancellationToken);
        }
        catch (Exception exception)
        {
            logger.LogError(
                exception,
                "Failed to update hotel stats for booking {BookingId}",
                notification.BookingId);
        }
    }
}
