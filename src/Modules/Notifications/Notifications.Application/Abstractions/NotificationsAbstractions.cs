using BookingHub.BuildingBlocks.Application.Abstractions.Persistence;
using BookingHub.Modules.Notifications.Contracts;
using BookingHub.Modules.Notifications.Domain.Entities;

namespace BookingHub.Modules.Notifications.Application.Abstractions;

public static class NotificationsModuleConstants
{
    public const string ModuleName = "Notifications";
}

public interface INotificationsUnitOfWork : IUnitOfWork;

public interface IEmailSender
{
    Task SendBookingConfirmationAsync(
        string recipientEmail,
        string guestName,
        string hotelName,
        string roomTypeName,
        DateOnly checkIn,
        DateOnly checkOut,
        decimal totalPrice,
        string currency,
        CancellationToken cancellationToken = default);

    Task SendBookingCancellationAsync(
        string recipientEmail,
        string guestName,
        string hotelName,
        string roomTypeName,
        decimal cancellationFee,
        string currency,
        CancellationToken cancellationToken = default);
}

public interface INotificationDeliveryRepository
{
    Task AddAsync(NotificationDelivery delivery, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<NotificationDeliveryDto>> GetByBookingIdAsync(
        Guid bookingId,
        CancellationToken cancellationToken = default);
}
