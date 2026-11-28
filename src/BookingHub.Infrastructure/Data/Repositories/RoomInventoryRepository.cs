using BookingHub.Application.Abstractions.Persistence;
using BookingHub.Domain.Entities;
using BookingHub.Domain.Identifiers;
using BookingHub.Domain.ValueObjects;
using Microsoft.EntityFrameworkCore;

namespace BookingHub.Infrastructure.Data.Repositories;

public sealed class RoomInventoryRepository(AppDbContext dbContext) : IRoomInventoryRepository
{
    public async Task<IReadOnlyList<RoomInventory>> GetForStayAsync(
        RoomTypeId roomTypeId,
        DateRange stay,
        CancellationToken cancellationToken = default) =>
        await dbContext.RoomInventories
            .Where(inventory =>
                inventory.RoomTypeId == roomTypeId &&
                inventory.Date >= stay.CheckIn &&
                inventory.Date < stay.CheckOut)
            .OrderBy(inventory => inventory.Date)
            .ToListAsync(cancellationToken);

    public async Task AddRangeAsync(
        IEnumerable<RoomInventory> inventories,
        CancellationToken cancellationToken = default) =>
        await dbContext.RoomInventories.AddRangeAsync(inventories, cancellationToken);
}
