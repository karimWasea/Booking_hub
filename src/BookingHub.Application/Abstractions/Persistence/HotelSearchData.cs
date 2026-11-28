using BookingHub.Domain.Entities;
using BookingHub.Domain.Identifiers;

namespace BookingHub.Application.Abstractions.Persistence;

public sealed record HotelSearchCriteria(
    string? City,
    DateOnly? CheckIn,
    DateOnly? CheckOut,
    int Guests,
    int Page,
    int PageSize);

public sealed record HotelSearchData(
    IReadOnlyList<Hotel> Hotels,
    int TotalCount,
    IReadOnlyDictionary<RoomTypeId, IReadOnlyList<RoomInventory>> Inventories);
