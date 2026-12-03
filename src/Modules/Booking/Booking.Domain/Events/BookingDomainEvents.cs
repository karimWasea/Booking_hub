using BookingHub.BuildingBlocks.Domain.Primitives;
using BookingHub.Modules.Booking.Domain.Identifiers;
using BookingHub.Modules.Booking.Domain.ValueObjects;

namespace BookingHub.Modules.Booking.Domain.Events;

public sealed record BookingCreatedDomainEvent(
    Guid EventId,
    DateTimeOffset OccurredAtUtc,
    BookingId BookingId,
    HotelRefId HotelId,
    string HotelName,
    string HotelCity,
    RoomTypeRefId RoomTypeId,
    string RoomTypeName,
    string GuestName,
    Email GuestEmail,
    DateRange Stay,
    Money TotalPrice) : IDomainEvent;

public sealed record BookingConfirmedDomainEvent(
    Guid EventId,
    DateTimeOffset OccurredAtUtc,
    BookingId BookingId,
    HotelRefId HotelId,
    RoomTypeRefId RoomTypeId) : IDomainEvent;

public sealed record BookingCancelledDomainEvent(
    Guid EventId,
    DateTimeOffset OccurredAtUtc,
    BookingId BookingId,
    HotelRefId HotelId,
    string HotelName,
    RoomTypeRefId RoomTypeId,
    string RoomTypeName,
    string GuestName,
    Email GuestEmail,
    DateRange Stay,
    Money CancellationFee) : IDomainEvent;

public sealed record BookingCompletedDomainEvent(
    Guid EventId,
    DateTimeOffset OccurredAtUtc,
    BookingId BookingId,
    HotelRefId HotelId) : IDomainEvent;
