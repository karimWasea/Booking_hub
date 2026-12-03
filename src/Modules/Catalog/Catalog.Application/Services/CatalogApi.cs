using BookingHub.Modules.Catalog.Application.Abstractions;
using BookingHub.Modules.Catalog.Contracts;

namespace BookingHub.Modules.Catalog.Application.Services;

public sealed class CatalogApi(IHotelReadRepository hotels) : ICatalogApi
{
    public Task<CatalogRoomTypeDto?> GetRoomTypeAsync(
        Guid roomTypeId,
        CancellationToken cancellationToken = default) =>
        hotels.GetCatalogRoomTypeAsync(roomTypeId, cancellationToken);

    public Task<CatalogHotelSummaryDto?> GetHotelSummaryAsync(
        Guid hotelId,
        CancellationToken cancellationToken = default) =>
        hotels.GetCatalogHotelSummaryAsync(hotelId, cancellationToken);

    public Task<IReadOnlyList<CatalogHotelSnapshotDto>> GetAllHotelSnapshotsAsync(
        CancellationToken cancellationToken = default) =>
        hotels.GetAllHotelSnapshotsAsync(cancellationToken);
}
