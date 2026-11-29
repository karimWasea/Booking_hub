using Mediator;

namespace BookingHub.Application.Features.Bookings.Events;

public sealed record BookingCreatedNotification(
    Guid BookingId,
    Guid RoomTypeId,
    DateOnly CheckIn,
    DateOnly CheckOut,
    decimal TotalPrice,
    string Currency,
    DateTimeOffset OccurredAtUtc) : INotification;

public sealed record BookingConfirmedNotification(
    Guid BookingId,
    Guid RoomTypeId,
    DateTimeOffset OccurredAtUtc) : INotification;

public sealed record BookingCancelledNotification(
    Guid BookingId,
    Guid RoomTypeId,
    decimal CancellationFee,
    string Currency,
    DateTimeOffset OccurredAtUtc) : INotification;

public sealed record BookingCompletedNotification(
    Guid BookingId,
    DateTimeOffset OccurredAtUtc) : INotification;
