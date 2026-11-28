using BookingHub.Domain.Entities;
using BookingHub.Domain.Identifiers;
using BookingHub.Domain.ValueObjects;

namespace BookingHub.Application.Abstractions.Persistence;

public interface IRoomInventoryRepository
{
    Task<IReadOnlyList<RoomInventory>> GetForStayAsync(
        RoomTypeId roomTypeId,
        DateRange stay,
        CancellationToken cancellationToken);

    Task AddRangeAsync(IEnumerable<RoomInventory> inventories, CancellationToken cancellationToken);
}
