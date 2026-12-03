using BookingHub.BuildingBlocks.Application.Abstractions.Events;
using BookingHub.BuildingBlocks.Domain.Primitives;
using BookingHub.Modules.Catalog.Domain.Events;
using Mediator;

namespace BookingHub.Modules.Catalog.Application.Events;

public sealed record HotelCreatedNotification(
    Guid EventId,
    DateTimeOffset OccurredAtUtc,
    Guid HotelId,
    string Name,
    string City,
    string Address,
    int Stars,
    string? Description) : INotification;

public sealed record HotelUpdatedNotification(
    Guid EventId,
    DateTimeOffset OccurredAtUtc,
    Guid HotelId,
    string Name,
    string City,
    string Address,
    int Stars,
    string? Description) : INotification;

public sealed record HotelDeletedNotification(
    Guid EventId,
    DateTimeOffset OccurredAtUtc,
    Guid HotelId) : INotification;

public sealed record RoomTypeAddedNotification(
    Guid EventId,
    DateTimeOffset OccurredAtUtc,
    Guid HotelId,
    Guid RoomTypeId,
    string RoomTypeName,
    int Capacity,
    decimal PricePerNight,
    string Currency,
    int Count) : INotification;

public sealed record RoomTypePriceChangedNotification(
    Guid EventId,
    DateTimeOffset OccurredAtUtc,
    Guid HotelId,
    Guid RoomTypeId,
    decimal OldPrice,
    decimal NewPrice,
    string Currency) : INotification;

public sealed class CatalogDomainEventMapper : IDomainEventMapper
{
    public INotification? TryMap(IDomainEvent domainEvent) =>
        domainEvent switch
        {
            HotelCreatedDomainEvent e => new HotelCreatedNotification(
                e.EventId,
                e.OccurredAtUtc,
                e.HotelId.Value,
                e.Name,
                e.City,
                e.Street,
                e.Stars,
                e.Description),

            HotelUpdatedDomainEvent e => new HotelUpdatedNotification(
                e.EventId,
                e.OccurredAtUtc,
                e.HotelId.Value,
                e.Name,
                e.City,
                e.Street,
                e.Stars,
                e.Description),

            HotelDeletedDomainEvent e => new HotelDeletedNotification(
                e.EventId,
                e.OccurredAtUtc,
                e.HotelId.Value),

            RoomTypeAddedDomainEvent e => new RoomTypeAddedNotification(
                e.EventId,
                e.OccurredAtUtc,
                e.HotelId.Value,
                e.RoomTypeId.Value,
                e.RoomTypeName,
                e.Capacity,
                e.PricePerNight.Amount,
                e.PricePerNight.Currency,
                e.Count),

            RoomTypePriceChangedDomainEvent e => new RoomTypePriceChangedNotification(
                e.EventId,
                e.OccurredAtUtc,
                e.HotelId.Value,
                e.RoomTypeId.Value,
                e.OldPrice.Amount,
                e.NewPrice.Amount,
                e.NewPrice.Currency),

            _ => null
        };
}
