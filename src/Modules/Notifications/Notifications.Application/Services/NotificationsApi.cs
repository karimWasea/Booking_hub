using BookingHub.Modules.Notifications.Application.Abstractions;
using BookingHub.Modules.Notifications.Contracts;

namespace BookingHub.Modules.Notifications.Application.Services;

public sealed class NotificationsApi(INotificationDeliveryRepository deliveries) : INotificationsApi
{
    public Task<IReadOnlyList<NotificationDeliveryDto>> GetDeliveriesForBookingAsync(
        Guid bookingId,
        CancellationToken cancellationToken = default) =>
        deliveries.GetByBookingIdAsync(bookingId, cancellationToken);
}
