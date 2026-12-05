using BookingHub.BuildingBlocks.Infrastructure.Persistence;
using BookingHub.Modules.Catalog.Contracts;
using BookingHub.Modules.Search.Domain.Models;
using Microsoft.EntityFrameworkCore;

namespace BookingHub.Modules.Search.Infrastructure.Data;

/// <summary>
/// Populates the Search module's read model from Catalog's public contract on startup
/// seeding so Search never touches Catalog's schema directly, using batched inserts
/// to efficiently project thousands of hotels.
/// </summary>
public sealed class SearchDataSeeder(
    SearchDbContext dbContext,
    ICatalogApi catalogApi) : IModuleDataSeeder
{
    private const int BatchSize = 500;

    public int Order => 20;

    public async Task SeedAsync(CancellationToken cancellationToken = default)
    {
        IReadOnlyList<CatalogHotelSnapshotDto> snapshots =
            await catalogApi.GetAllHotelSnapshotsAsync(cancellationToken);

        if (snapshots.Count == 0)
        {
            return;
        }

        HashSet<Guid> existingIds = (await dbContext.HotelListings
                .AsNoTracking()
                .Select(h => h.Id)
                .ToListAsync(cancellationToken))
            .ToHashSet();

        List<CatalogHotelSnapshotDto> missing = snapshots
            .Where(h => !existingIds.Contains(h.Id))
            .ToList();

        if (missing.Count == 0)
        {
            return;
        }

        bool previousAutoDetect = dbContext.ChangeTracker.AutoDetectChangesEnabled;
        dbContext.ChangeTracker.AutoDetectChangesEnabled = false;

        try
        {
            List<HotelListing> hotelBatch = new(BatchSize);

            for (int i = 0; i < missing.Count; i++)
            {
                CatalogHotelSnapshotDto snapshot = missing[i];
                HotelListing listing = new()
                {
                    Id = snapshot.Id,
                    Name = snapshot.Name,
                    City = snapshot.City,
                    Address = snapshot.Address,
                    Stars = snapshot.Stars,
                    Description = snapshot.Description,
                    RoomTypes = snapshot.RoomTypes
                        .Select(rt => new RoomTypeListing
                        {
                            Id = rt.Id,
                            HotelId = snapshot.Id,
                            Name = rt.Name,
                            Capacity = rt.Capacity,
                            PricePerNight = rt.PricePerNight,
                            Currency = rt.Currency,
                            Count = rt.Count
                        })
                        .ToList()
                };

                hotelBatch.Add(listing);

                if (hotelBatch.Count >= BatchSize || i == missing.Count - 1)
                {
                    dbContext.HotelListings.AddRange(hotelBatch);
                    await dbContext.SaveChangesAsync(cancellationToken);
                    dbContext.ChangeTracker.Clear();
                    hotelBatch.Clear();
                }
            }
        }
        finally
        {
            dbContext.ChangeTracker.AutoDetectChangesEnabled = previousAutoDetect;
        }
    }
}
