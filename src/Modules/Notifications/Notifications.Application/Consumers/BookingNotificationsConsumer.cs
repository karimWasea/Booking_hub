using BookingHub.BuildingBlocks.Application.Abstractions.Messaging;
using BookingHub.Modules.Booking.Contracts.Events;
using BookingHub.Modules.Notifications.Application.Abstractions;
using BookingHub.Modules.Notifications.Domain.Entities;
using Microsoft.Extensions.Logging;

namespace BookingHub.Modules.Notifications.Application.Consumers;

public sealed class BookingNotificationsConsumer(
    IEmailSender emailSender,
    INotificationDeliveryRepository deliveries,
    INotificationsUnitOfWork unitOfWork,
    TimeProvider timeProvider,
    ILogger<BookingNotificationsConsumer> logger)
    : IIntegrationEventHandler<BookingCreatedIntegrationEvent>,
      IIntegrationEventHandler<BookingCancelledIntegrationEvent>
{
    public async Task HandleAsync(
        BookingCreatedIntegrationEvent integrationEvent,
        CancellationToken cancellationToken = default)
    {
        try
        {
            await emailSender.SendBookingConfirmationAsync(
                integrationEvent.GuestEmail,
                integrationEvent.GuestName,
                integrationEvent.HotelName,
                integrationEvent.RoomTypeName,
                integrationEvent.CheckIn,
                integrationEvent.CheckOut,
                integrationEvent.TotalPrice,
                integrationEvent.Currency,
                cancellationToken);

            NotificationDelivery delivery = NotificationDelivery.CreateSent(
                integrationEvent.BookingId,
                integrationEvent.GuestEmail,
                "BookingConfirmation",
                $"Booking Confirmed: {integrationEvent.HotelName}",
                FormattableString.Invariant(
                    $"Stay at {integrationEvent.HotelName} ({integrationEvent.RoomTypeName}) from {integrationEvent.CheckIn:yyyy-MM-dd} to {integrationEvent.CheckOut:yyyy-MM-dd}. Total: {integrationEvent.TotalPrice:0.00} {integrationEvent.Currency}."),
                timeProvider.GetUtcNow());

            await deliveries.AddAsync(delivery, cancellationToken);
            await unitOfWork.SaveChangesAsync(cancellationToken);
        }
        catch (Exception exception)
        {
            // The booking is already committed; notification failures must not break the request.
            logger.LogError(
                exception,
                "Failed to dispatch booking confirmation notification for booking {BookingId}",
                integrationEvent.BookingId);
        }
    }

    public async Task HandleAsync(
        BookingCancelledIntegrationEvent integrationEvent,
        CancellationToken cancellationToken = default)
    {
        try
        {
            await emailSender.SendBookingCancellationAsync(
                integrationEvent.GuestEmail,
                integrationEvent.GuestName,
                integrationEvent.HotelName,
                integrationEvent.RoomTypeName,
                integrationEvent.CancellationFee,
                integrationEvent.Currency,
                cancellationToken);

            NotificationDelivery delivery = NotificationDelivery.CreateSent(
                integrationEvent.BookingId,
                integrationEvent.GuestEmail,
                "BookingCancellation",
                $"Booking Cancelled: {integrationEvent.HotelName}",
                FormattableString.Invariant(
                    $"Booking for {integrationEvent.HotelName} ({integrationEvent.RoomTypeName}) was cancelled. Fee: {integrationEvent.CancellationFee:0.00} {integrationEvent.Currency}."),
                timeProvider.GetUtcNow());

            await deliveries.AddAsync(delivery, cancellationToken);
            await unitOfWork.SaveChangesAsync(cancellationToken);
        }
        catch (Exception exception)
        {
            logger.LogError(
                exception,
                "Failed to dispatch booking cancellation notification for booking {BookingId}",
                integrationEvent.BookingId);
        }
    }
}
