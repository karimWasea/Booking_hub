using BookingHub.BuildingBlocks.Application.Abstractions.Messaging;

namespace BookingHub.Modules.Booking.Contracts.Events;

public sealed record BookingCreatedIntegrationEvent(
    Guid EventId,
    DateTimeOffset OccurredAtUtc,
    Guid BookingId,
    Guid HotelId,
    string HotelName,
    string HotelCity,
    Guid RoomTypeId,
    string RoomTypeName,
    string GuestName,
    string GuestEmail,
    DateOnly CheckIn,
    DateOnly CheckOut,
    decimal TotalPrice,
    string Currency) : IIntegrationEvent;

public sealed record BookingConfirmedIntegrationEvent(
    Guid EventId,
    DateTimeOffset OccurredAtUtc,
    Guid BookingId,
    Guid HotelId,
    Guid RoomTypeId) : IIntegrationEvent;

public sealed record BookingCancelledIntegrationEvent(
    Guid EventId,
    DateTimeOffset OccurredAtUtc,
    Guid BookingId,
    Guid HotelId,
    string HotelName,
    Guid RoomTypeId,
    string RoomTypeName,
    string GuestName,
    string GuestEmail,
    DateOnly CheckIn,
    DateOnly CheckOut,
    decimal CancellationFee,
    string Currency) : IIntegrationEvent;

public sealed record BookingCompletedIntegrationEvent(
    Guid EventId,
    DateTimeOffset OccurredAtUtc,
    Guid BookingId,
    Guid HotelId) : IIntegrationEvent;
