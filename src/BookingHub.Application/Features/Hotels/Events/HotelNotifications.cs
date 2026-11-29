using Mediator;

namespace BookingHub.Application.Features.Hotels.Events;

public sealed record HotelCreatedNotification(
    Guid HotelId,
    string Name,
    string City,
    DateTimeOffset OccurredAtUtc) : INotification;

public sealed record RoomTypeAddedNotification(
    Guid HotelId,
    Guid RoomTypeId,
    string RoomTypeName,
    int Count,
    DateTimeOffset OccurredAtUtc) : INotification;

public sealed record RoomTypePriceChangedNotification(
    Guid HotelId,
    Guid RoomTypeId,
    decimal OldPrice,
    string OldCurrency,
    decimal NewPrice,
    string NewCurrency,
    DateTimeOffset OccurredAtUtc) : INotification;
