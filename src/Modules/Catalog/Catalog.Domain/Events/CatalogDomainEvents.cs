using BookingHub.BuildingBlocks.Domain.Primitives;
using BookingHub.Modules.Catalog.Domain.Identifiers;
using BookingHub.Modules.Catalog.Domain.ValueObjects;

namespace BookingHub.Modules.Catalog.Domain.Events;

public sealed record HotelCreatedDomainEvent(
    Guid EventId,
    DateTimeOffset OccurredAtUtc,
    HotelId HotelId,
    string Name,
    string City,
    string Street,
    int Stars,
    string? Description) : IDomainEvent;

public sealed record HotelUpdatedDomainEvent(
    Guid EventId,
    DateTimeOffset OccurredAtUtc,
    HotelId HotelId,
    string Name,
    string City,
    string Street,
    int Stars,
    string? Description) : IDomainEvent;

public sealed record HotelDeletedDomainEvent(
    Guid EventId,
    DateTimeOffset OccurredAtUtc,
    HotelId HotelId) : IDomainEvent;

public sealed record RoomTypeAddedDomainEvent(
    Guid EventId,
    DateTimeOffset OccurredAtUtc,
    HotelId HotelId,
    RoomTypeId RoomTypeId,
    string RoomTypeName,
    int Capacity,
    Money PricePerNight,
    int Count) : IDomainEvent;

public sealed record RoomTypePriceChangedDomainEvent(
    Guid EventId,
    DateTimeOffset OccurredAtUtc,
    HotelId HotelId,
    RoomTypeId RoomTypeId,
    Money OldPrice,
    Money NewPrice) : IDomainEvent;
