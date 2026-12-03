namespace BookingHub.Modules.Search.Contracts.Dtos;

public sealed record SearchHotelsRequest
{
    public string? City { get; init; }
    public DateOnly? CheckIn { get; init; }
    public DateOnly? CheckOut { get; init; }
    public int? Guests { get; init; }
    public int? Page { get; init; }
    public int? PageSize { get; init; }
}

public sealed record AvailableRoomTypeResponse(
    Guid Id,
    string Name,
    int Capacity,
    decimal PricePerNight,
    int AvailableCount,
    decimal? TotalPrice,
    string Currency = "USD");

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

public sealed record HotelStatsDto(
    Guid HotelId,
    string HotelName,
    string City,
    int TotalBookings,
    decimal TotalRevenue,
    string Currency,
    DateTimeOffset LastBookedAtUtc,
    DateTimeOffset UpdatedAtUtc);
