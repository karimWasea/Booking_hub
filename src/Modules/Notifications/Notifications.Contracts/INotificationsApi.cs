namespace BookingHub.Modules.Notifications.Contracts;

public interface INotificationsApi
{
    Task<IReadOnlyList<NotificationDeliveryDto>> GetDeliveriesForBookingAsync(
        Guid bookingId,
        CancellationToken cancellationToken = default);
}

public sealed record NotificationDeliveryDto(
    Guid Id,
    Guid BookingId,
    string RecipientEmail,
    string NotificationType,
    string Subject,
    string Status,
    DateTimeOffset SentAtUtc);
