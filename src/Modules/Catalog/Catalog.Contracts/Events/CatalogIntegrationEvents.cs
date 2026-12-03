using BookingHub.BuildingBlocks.Application.Abstractions.Messaging;

namespace BookingHub.Modules.Catalog.Contracts.Events;

public sealed record HotelCreatedIntegrationEvent(
    Guid EventId,
    DateTimeOffset OccurredAtUtc,
    Guid HotelId,
    string Name,
    string City,
    string Address,
    int Stars,
    string? Description) : IIntegrationEvent;

public sealed record HotelUpdatedIntegrationEvent(
    Guid EventId,
    DateTimeOffset OccurredAtUtc,
    Guid HotelId,
    string Name,
    string City,
    string Address,
    int Stars,
    string? Description) : IIntegrationEvent;

public sealed record HotelDeletedIntegrationEvent(
    Guid EventId,
    DateTimeOffset OccurredAtUtc,
    Guid HotelId) : IIntegrationEvent;

public sealed record RoomTypeAddedIntegrationEvent(
    Guid EventId,
    DateTimeOffset OccurredAtUtc,
    Guid HotelId,
    Guid RoomTypeId,
    string Name,
    int Capacity,
    decimal PricePerNight,
    string Currency,
    int Count) : IIntegrationEvent;

public sealed record RoomTypePriceChangedIntegrationEvent(
    Guid EventId,
    DateTimeOffset OccurredAtUtc,
    Guid HotelId,
    Guid RoomTypeId,
    decimal OldPrice,
    decimal NewPrice,
    string Currency) : IIntegrationEvent;
