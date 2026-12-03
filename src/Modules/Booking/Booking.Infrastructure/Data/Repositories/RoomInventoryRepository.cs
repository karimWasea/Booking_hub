using BookingHub.Modules.Booking.Application.Abstractions;
using BookingHub.Modules.Booking.Domain.Entities;
using BookingHub.Modules.Booking.Domain.Identifiers;
using BookingHub.Modules.Booking.Domain.ValueObjects;
using Microsoft.EntityFrameworkCore;

namespace BookingHub.Modules.Booking.Infrastructure.Data.Repositories;

public sealed class RoomInventoryRepository(BookingDbContext dbContext) : IRoomInventoryRepository
{
    public async Task<IReadOnlyList<RoomInventory>> GetForStayAsync(
        RoomTypeRefId roomTypeId,
        DateRange stay,
        CancellationToken cancellationToken = default) =>
        await dbContext.RoomInventories
            .Where(inv =>
                inv.RoomTypeId == roomTypeId &&
                inv.Date >= stay.CheckIn &&
                inv.Date < stay.CheckOut)
            .OrderBy(inv => inv.Date)
            .ToListAsync(cancellationToken);

    public async Task AddRangeAsync(
        IEnumerable<RoomInventory> inventories,
        CancellationToken cancellationToken = default) =>
        await dbContext.RoomInventories.AddRangeAsync(inventories, cancellationToken);
}
