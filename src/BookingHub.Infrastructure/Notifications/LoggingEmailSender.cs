using BookingHub.Application.Abstractions.Notifications;
using Microsoft.Extensions.Logging;

namespace BookingHub.Infrastructure.Notifications;

public sealed class LoggingEmailSender(ILogger<LoggingEmailSender> logger) : IEmailSender
{
    public Task SendBookingConfirmationAsync(
        string guestEmail,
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
            "Sending booking confirmation email for {HotelName} ({RoomTypeName}, {CheckIn}..{CheckOut}, total {TotalPrice} {Currency})",
            hotelName,
            roomTypeName,
            checkIn,
            checkOut,
            totalPrice,
            currency);

        return Task.CompletedTask;
    }
}
