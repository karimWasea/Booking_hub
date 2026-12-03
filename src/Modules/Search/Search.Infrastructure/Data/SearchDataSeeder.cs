using BookingHub.BuildingBlocks.Infrastructure.Persistence;
using BookingHub.Modules.Catalog.Contracts;
using BookingHub.Modules.Search.Application.Abstractions;
using Microsoft.EntityFrameworkCore;

namespace BookingHub.Modules.Search.Infrastructure.Data;

/// <summary>
/// Populates the Search module's read model from Catalog's public contract on initial
/// startup seeding so Search never touches Catalog's schema directly.
/// </summary>
public sealed class SearchDataSeeder(
    SearchDbContext dbContext,
    ICatalogApi catalogApi,
    ISearchProjectionStore projectionStore) : IModuleDataSeeder
{
    public int Order => 20;

    public async Task SeedAsync(CancellationToken cancellationToken = default)
    {
        if (await dbContext.HotelListings.AnyAsync(cancellationToken))
        {
            return;
        }

        IReadOnlyList<CatalogHotelSnapshotDto> snapshots =
            await catalogApi.GetAllHotelSnapshotsAsync(cancellationToken);

        foreach (CatalogHotelSnapshotDto hotel in snapshots)
        {
            await projectionStore.UpsertHotelAsync(
                hotel.Id,
                hotel.Name,
                hotel.City,
                hotel.Address,
                hotel.Stars,
                hotel.Description,
                cancellationToken);

            foreach (CatalogRoomTypeSnapshotDto rt in hotel.RoomTypes)
            {
                await projectionStore.UpsertRoomTypeAsync(
                    rt.Id,
                    hotel.Id,
                    rt.Name,
                    rt.Capacity,
                    rt.PricePerNight,
                    rt.Currency,
                    rt.Count,
                    cancellationToken);
            }
        }
    }
}
