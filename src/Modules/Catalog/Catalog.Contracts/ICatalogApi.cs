namespace BookingHub.Modules.Catalog.Contracts;

public interface ICatalogApi
{
    Task<CatalogRoomTypeDto?> GetRoomTypeAsync(
        Guid roomTypeId,
        CancellationToken cancellationToken = default);

    Task<CatalogHotelSummaryDto?> GetHotelSummaryAsync(
        Guid hotelId,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<CatalogHotelSnapshotDto>> GetAllHotelSnapshotsAsync(
        CancellationToken cancellationToken = default);
}

public sealed record CatalogRoomTypeDto(
    Guid RoomTypeId,
    Guid HotelId,
    string HotelName,
    string HotelCity,
    string Name,
    int Capacity,
    decimal PricePerNight,
    string Currency,
    int Count);

public sealed record CatalogHotelSummaryDto(
    Guid HotelId,
    string Name,
    string City,
    string Address,
    int Stars,
    string? Description);

public sealed record CatalogRoomTypeSnapshotDto(
    Guid Id,
    string Name,
    int Capacity,
    decimal PricePerNight,
    string Currency,
    int Count);

public sealed record CatalogHotelSnapshotDto(
    Guid Id,
    string Name,
    string City,
    string Address,
    int Stars,
    string? Description,
    IReadOnlyList<CatalogRoomTypeSnapshotDto> RoomTypes);
