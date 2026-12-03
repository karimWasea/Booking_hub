using BookingHub.Modules.Catalog.Application.Abstractions;
using BookingHub.Modules.Catalog.Domain.Entities;
using BookingHub.Modules.Catalog.Domain.Identifiers;
using Microsoft.EntityFrameworkCore;

namespace BookingHub.Modules.Catalog.Infrastructure.Data.Repositories;

public sealed class HotelRepository(CatalogDbContext dbContext) : IHotelRepository
{
    public Task<Hotel?> GetByIdForUpdateAsync(HotelId id, CancellationToken cancellationToken = default) =>
        dbContext.Hotels.FirstOrDefaultAsync(h => h.Id == id, cancellationToken);

    public Task<Hotel?> GetByIdWithRoomTypesForUpdateAsync(
        HotelId id,
        CancellationToken cancellationToken = default) =>
        dbContext.Hotels
            .Include(h => h.RoomTypes)
            .FirstOrDefaultAsync(h => h.Id == id, cancellationToken);

    public async Task AddAsync(Hotel hotel, CancellationToken cancellationToken = default) =>
        await dbContext.Hotels.AddAsync(hotel, cancellationToken);

    public void Remove(Hotel hotel) => dbContext.Hotels.Remove(hotel);
}
