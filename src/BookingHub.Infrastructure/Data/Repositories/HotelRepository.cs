using System.Data;
using BookingHub.Application.Abstractions.Persistence;
using BookingHub.Domain.Entities;
using BookingHub.Domain.Identifiers;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace BookingHub.Infrastructure.Data.Repositories;

public sealed class HotelRepository(AppDbContext dbContext) : IHotelRepository
{
    public async Task<IReadOnlyList<Hotel>> GetAllAsync(CancellationToken cancellationToken = default) =>
        await dbContext.Hotels
            .AsNoTracking()
            .OrderBy(hotel => hotel.Name)
            .ToListAsync(cancellationToken);

    public Task<Hotel?> GetByIdAsync(HotelId id, CancellationToken cancellationToken = default) =>
        dbContext.Hotels.FirstOrDefaultAsync(hotel => hotel.Id == id, cancellationToken);

    public Task<Hotel?> GetByIdWithRoomTypesAsync(HotelId id, CancellationToken cancellationToken = default) =>
        dbContext.Hotels
            .Include(hotel => hotel.RoomTypes)
            .FirstOrDefaultAsync(hotel => hotel.Id == id, cancellationToken);

    public async Task<Hotel?> GetByIdForUpdateAsync(HotelId id, CancellationToken cancellationToken = default)
    {
        Hotel? hotel = await dbContext.Hotels
            .FromSqlInterpolated($"SELECT * FROM hotels WHERE \"Id\" = {id.Value} FOR UPDATE")
            .OrderBy(h => h.Id)
            .FirstOrDefaultAsync(cancellationToken);

        if (hotel is not null)
        {
            await dbContext.Entry(hotel)
                .Collection(h => h.RoomTypes)
                .LoadAsync(cancellationToken);
        }

        return hotel;
    }

    public Task<Hotel?> GetByIdNoTrackingAsync(HotelId id, CancellationToken cancellationToken = default) =>
        dbContext.Hotels
            .AsNoTracking()
            .FirstOrDefaultAsync(hotel => hotel.Id == id, cancellationToken);

    public Task<bool> ExistsAsync(HotelId id, CancellationToken cancellationToken = default) =>
        dbContext.Hotels
            .AsNoTracking()
            .AnyAsync(hotel => hotel.Id == id, cancellationToken);

    public async Task AddAsync(Hotel hotel, CancellationToken cancellationToken = default) =>
        await dbContext.Hotels.AddAsync(hotel, cancellationToken);

    public void Remove(Hotel hotel) => dbContext.Hotels.Remove(hotel);

    public async Task<IReadOnlyList<RoomType>> GetRoomTypesAsync(
        HotelId hotelId,
        CancellationToken cancellationToken = default) =>
        await dbContext.RoomTypes
            .AsNoTracking()
            .Where(roomType => roomType.HotelId == hotelId)
            .OrderBy(roomType => roomType.PricePerNight.Amount)
            .ThenBy(roomType => roomType.Name)
            .ToListAsync(cancellationToken);

    public Task<bool> RoomTypeNameExistsAsync(
        HotelId hotelId,
        string name,
        CancellationToken cancellationToken = default) =>
        dbContext.RoomTypes
            .AsNoTracking()
            .AnyAsync(
                roomType => roomType.HotelId == hotelId && roomType.Name.ToLower() == name.ToLower(),
                cancellationToken);

    public async Task AddRoomTypeAsync(RoomType roomType, CancellationToken cancellationToken = default) =>
        await dbContext.RoomTypes.AddAsync(roomType, cancellationToken);

    public Task<bool> HasBookingsAsync(HotelId hotelId, CancellationToken cancellationToken = default) =>
        dbContext.Bookings
            .AsNoTracking()
            .AnyAsync(booking => booking.RoomType.HotelId == hotelId, cancellationToken);

    public async Task<HotelSearchData> SearchAsync(
        HotelSearchCriteria criteria,
        CancellationToken cancellationToken = default)
    {
        bool hasDateRange = criteria.CheckIn.HasValue && criteria.CheckOut.HasValue;

        // Use a RepeatableRead MVCC snapshot so count, page items, and room inventories
        // observe a consistent point-in-time view under concurrent booking traffic.
        await using IDbContextTransaction? snapshot =
            hasDateRange && dbContext.Database.CurrentTransaction is null
                ? await dbContext.Database.BeginTransactionAsync(IsolationLevel.RepeatableRead, cancellationToken)
                : null;

        IQueryable<Hotel> query = dbContext.Hotels.AsNoTracking();

        if (!string.IsNullOrWhiteSpace(criteria.City))
        {
            string cityFilter = criteria.City.Trim().ToLower();
            query = query.Where(hotel => hotel.Address.City.ToLower().Contains(cityFilter));
        }

        if (hasDateRange)
        {
            DateOnly from = criteria.CheckIn!.Value;
            DateOnly to = criteria.CheckOut!.Value;

            query = query.Where(hotel => hotel.RoomTypes.Any(rt =>
                rt.Capacity >= criteria.Guests &&
                rt.Count > 0 &&
                !dbContext.RoomInventories.Any(inv =>
                    inv.RoomTypeId == rt.Id &&
                    inv.Date >= from &&
                    inv.Date < to &&
                    inv.ReservedCount >= inv.TotalCount)));
        }
        else
        {
            query = query.Where(hotel => hotel.RoomTypes.Any(
                rt => rt.Capacity >= criteria.Guests && rt.Count > 0));
        }

        int totalCount = await query.CountAsync(cancellationToken);

        List<Hotel> hotels = await query
            .OrderByDescending(hotel => hotel.Stars)
            .ThenBy(hotel => hotel.Name)
            .ThenBy(hotel => hotel.Id)
            .Skip((criteria.Page - 1) * criteria.PageSize)
            .Take(criteria.PageSize)
            .Include(hotel => hotel.RoomTypes.Where(
                roomType => roomType.Capacity >= criteria.Guests && roomType.Count > 0))
            .ToListAsync(cancellationToken);

        Dictionary<RoomTypeId, IReadOnlyList<RoomInventory>> inventoriesByRoomType = new();
        if (hasDateRange && hotels.Count > 0)
        {
            DateOnly from = criteria.CheckIn!.Value;
            DateOnly to = criteria.CheckOut!.Value;
            List<RoomTypeId> roomTypeIds = hotels
                .SelectMany(hotel => hotel.RoomTypes.Select(roomType => roomType.Id))
                .ToList();

            if (roomTypeIds.Count > 0)
            {
                List<RoomInventory> inventories = await dbContext.RoomInventories
                    .AsNoTracking()
                    .Where(inv =>
                        roomTypeIds.Contains(inv.RoomTypeId) &&
                        inv.Date >= from &&
                        inv.Date < to)
                    .OrderBy(inv => inv.Date)
                    .ToListAsync(cancellationToken);

                inventoriesByRoomType = inventories
                    .GroupBy(inv => inv.RoomTypeId)
                    .ToDictionary(
                        group => group.Key,
                        group => (IReadOnlyList<RoomInventory>)group.ToList());
            }
        }

        if (snapshot is not null)
        {
            await snapshot.CommitAsync(cancellationToken);
        }

        return new HotelSearchData(hotels, totalCount, inventoriesByRoomType);
    }
}
