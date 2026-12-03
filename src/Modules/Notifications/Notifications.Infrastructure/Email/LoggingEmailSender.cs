using BookingHub.Modules.Notifications.Application.Abstractions;
using Microsoft.Extensions.Logging;

namespace BookingHub.Modules.Notifications.Infrastructure.Email;

public sealed class LoggingEmailSender(ILogger<LoggingEmailSender> logger) : IEmailSender
{
    public Task SendBookingConfirmationAsync(
        string recipientEmail,
        string guestName,
        string hotelName,
        string roomTypeName,
        DateOnly checkIn,
        DateOnly checkOut,
        decimal totalPrice,
        string currency,
        CancellationToken cancellationToken = default)
    {
        logger.LogInformation(
            "Confirmation email queued for hotel {HotelName} ({RoomTypeName}), stay {CheckIn:yyyy-MM-dd} to {CheckOut:yyyy-MM-dd}, total {TotalPrice} {Currency}",
            hotelName,
            roomTypeName,
            checkIn,
            checkOut,
            totalPrice,
            currency);

        return Task.CompletedTask;
    }

    public Task SendBookingCancellationAsync(
        string recipientEmail,
        string guestName,
        string hotelName,
        string roomTypeName,
        decimal cancellationFee,
        string currency,
        CancellationToken cancellationToken = default)
    {
        logger.LogInformation(
            "Cancellation email queued for hotel {HotelName} ({RoomTypeName}), fee {CancellationFee} {Currency}",
            hotelName,
            roomTypeName,
            cancellationFee,
            currency);

        return Task.CompletedTask;
    }
}
