using BookingHub.Application.Abstractions.Notifications;
using BookingHub.Application.Abstractions.Read;
using Mediator;
using Microsoft.Extensions.Logging;

namespace BookingHub.Application.Features.Bookings.Events;

/// <summary>
/// T38: sends the guest a booking confirmation. This handler is independent from
/// the read-model updater; either can be changed or removed on its own.
/// </summary>
public sealed class SendConfirmationEmailHandler(
    IBookingReadRepository bookings,
    IEmailSender emailSender,
    ILogger<SendConfirmationEmailHandler> logger) : INotificationHandler<BookingCreatedNotification>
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
                    "Cannot send confirmation email: booking {BookingId} was not found",
                    notification.BookingId);
                return;
            }

            await emailSender.SendBookingConfirmationAsync(
                booking.GuestEmail,
                booking.GuestName,
                booking.HotelName,
                booking.RoomTypeName,
                booking.CheckIn,
                booking.CheckOut,
                booking.TotalPrice,
                booking.Currency,
                cancellationToken);
        }
        catch (Exception exception)
        {
            // The booking is already committed. A notification failure must not turn
            // a successful booking into a failed HTTP request.
            logger.LogError(
                exception,
                "Failed to send confirmation email for booking {BookingId}",
                notification.BookingId);
        }
    }
}
