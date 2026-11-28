using BookingHub.Domain.Identifiers;
using BookingHub.Domain.Primitives;
using BookingHub.Domain.ValueObjects;

namespace BookingHub.Domain.Events;

public sealed record HotelCreatedDomainEvent(
    Guid EventId,
    DateTimeOffset OccurredAtUtc,
    HotelId HotelId,
    string Name,
    string City) : IDomainEvent;

public sealed record RoomTypeAddedDomainEvent(
    Guid EventId,
    DateTimeOffset OccurredAtUtc,
    HotelId HotelId,
    RoomTypeId RoomTypeId,
    string RoomTypeName,
    int Count) : IDomainEvent;

public sealed record RoomTypePriceChangedDomainEvent(
    Guid EventId,
    DateTimeOffset OccurredAtUtc,
    HotelId HotelId,
    RoomTypeId RoomTypeId,
    Money OldPrice,
    Money NewPrice) : IDomainEvent;

public sealed record BookingCreatedDomainEvent(
    Guid EventId,
    DateTimeOffset OccurredAtUtc,
    BookingId BookingId,
    RoomTypeId RoomTypeId,
    DateRange Stay,
    Money TotalPrice) : IDomainEvent;

public sealed record BookingConfirmedDomainEvent(
    Guid EventId,
    DateTimeOffset OccurredAtUtc,
    BookingId BookingId,
    RoomTypeId RoomTypeId) : IDomainEvent;

public sealed record BookingCancelledDomainEvent(
    Guid EventId,
    DateTimeOffset OccurredAtUtc,
    BookingId BookingId,
    RoomTypeId RoomTypeId,
    Money CancellationFee) : IDomainEvent;

public sealed record BookingCompletedDomainEvent(
    Guid EventId,
    DateTimeOffset OccurredAtUtc,
    BookingId BookingId) : IDomainEvent;
