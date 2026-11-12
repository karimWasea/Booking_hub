using System.ComponentModel.DataAnnotations;

namespace BookingHub.Api.Dtos;

public sealed record SearchHotelsRequest
{
    public string? City { get; init; }
    public DateOnly? CheckIn { get; init; }
    public DateOnly? CheckOut { get; init; }

    [Range(1, 20)]
    public int? Guests { get; init; }

    [Range(1, int.MaxValue)]
    public int? Page { get; init; }

    [Range(1, 100)]
    public int? PageSize { get; init; }
}

public sealed record AvailableRoomTypeResponse(
    Guid Id,
    string Name,
    int Capacity,
    decimal PricePerNight,
    int AvailableCount,
    decimal? TotalPrice);

public sealed record HotelSearchItemResponse(
    Guid Id,
    string Name,
    string City,
    string Address,
    int Stars,
    string? Description,
    IReadOnlyList<AvailableRoomTypeResponse> RoomTypes);

public sealed record PagedResponse<T>(
    IReadOnlyList<T> Items,
    int Page,
    int PageSize,
    int TotalCount,
    int TotalPages);
