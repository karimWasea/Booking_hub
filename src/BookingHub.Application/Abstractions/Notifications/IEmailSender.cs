namespace BookingHub.Application.Abstractions.Notifications;

public interface IEmailSender
{
    Task SendBookingConfirmationAsync(
        string guestEmail,
        string guestName,
        string hotelName,
        string roomTypeName,
        DateOnly checkIn,
        DateOnly checkOut,
        decimal totalPrice,
        string currency,
        CancellationToken cancellationToken = default);
}
