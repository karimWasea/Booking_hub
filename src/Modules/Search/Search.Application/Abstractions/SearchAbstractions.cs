using BookingHub.Modules.Search.Contracts.Dtos;

namespace BookingHub.Modules.Search.Application.Abstractions;

public interface ISearchReadRepository
{
    Task<PagedResponse<HotelSearchItemResponse>> SearchAsync(
        SearchHotelsRequest request,
        CancellationToken cancellationToken = default);
}

public interface ISearchProjectionStore
{
    Task UpsertHotelAsync(
        Guid hotelId,
        string name,
        string city,
        string address,
        int stars,
        string? description,
        CancellationToken cancellationToken = default);

    Task DeleteHotelAsync(Guid hotelId, CancellationToken cancellationToken = default);

    Task UpsertRoomTypeAsync(
        Guid roomTypeId,
        Guid hotelId,
        string name,
        int capacity,
        decimal pricePerNight,
        string currency,
        int count,
        CancellationToken cancellationToken = default);

    Task UpdateRoomTypePriceAsync(
        Guid roomTypeId,
        decimal newPrice,
        string currency,
        CancellationToken cancellationToken = default);

    Task AdjustReservedCountAsync(
        Guid roomTypeId,
        DateOnly checkIn,
        DateOnly checkOut,
        int delta,
        CancellationToken cancellationToken = default);
}

public interface IHotelStatsStore
{
    Task IncrementAsync(
        Guid hotelId,
        string hotelName,
        string city,
        decimal revenue,
        string currency,
        DateTimeOffset bookedAtUtc,
        CancellationToken cancellationToken = default);

    Task UpdateHotelMetadataAsync(
        Guid hotelId,
        string hotelName,
        string city,
        DateTimeOffset updatedAtUtc,
        CancellationToken cancellationToken = default);

    Task<HotelStatsDto?> GetByHotelIdAsync(
        Guid hotelId,
        CancellationToken cancellationToken = default);
}
