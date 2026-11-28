using System.Data;
using BookingHub.Application.Abstractions.Persistence;
using BookingHub.Domain.Entities;
using BookingHub.Domain.ValueObjects;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace BookingHub.Infrastructure.Data.Repositories;

public sealed class HotelRepository(AppDbContext dbContext) : IHotelRepository
{
    public async Task<IReadOnlyList<Hotel>> GetAllAsync(CancellationToken cancellationToken) =>
        await dbContext.Hotels
            .AsNoTracking()
            .OrderBy(hotel => hotel.Name)
            .ToListAsync(cancellationToken);

    public Task<Hotel?> GetByIdAsync(Guid id, CancellationToken cancellationToken) =>
        dbContext.Hotels.FirstOrDefaultAsync(hotel => hotel.Id == id, cancellationToken);

    public Task<Hotel?> GetByIdForUpdateAsync(Guid id, CancellationToken cancellationToken) =>
        dbContext.Hotels
            .FromSqlInterpolated($"SELECT * FROM hotels WHERE \"Id\" = {id} FOR UPDATE")
            .OrderBy(hotel => hotel.Id)
            .FirstOrDefaultAsync(cancellationToken);

    public Task<Hotel?> GetByIdNoTrackingAsync(Guid id, CancellationToken cancellationToken) =>
        dbContext.Hotels
            .AsNoTracking()
            .FirstOrDefaultAsync(hotel => hotel.Id == id, cancellationToken);

    public Task<bool> ExistsAsync(Guid id, CancellationToken cancellationToken) =>
        dbContext.Hotels
            .AsNoTracking()
            .AnyAsync(hotel => hotel.Id == id, cancellationToken);

    public async Task AddAsync(Hotel hotel, CancellationToken cancellationToken) =>
        await dbContext.Hotels.AddAsync(hotel, cancellationToken);

    public void Remove(Hotel hotel) => dbContext.Hotels.Remove(hotel);

    public async Task<IReadOnlyList<RoomType>> GetRoomTypesAsync(
        Guid hotelId,
        CancellationToken cancellationToken) =>
        await dbContext.RoomTypes
            .AsNoTracking()
            .Where(roomType => roomType.HotelId == hotelId)
            .OrderBy(roomType => roomType.PricePerNight)
            .ThenBy(roomType => roomType.Name)
            .ToListAsync(cancellationToken);

    public Task<bool> RoomTypeNameExistsAsync(
        Guid hotelId,
        string name,
        CancellationToken cancellationToken) =>
        dbContext.RoomTypes
            .AsNoTracking()
            .AnyAsync(
                roomType => roomType.HotelId == hotelId && roomType.Name.ToLower() == name.ToLower(),
                cancellationToken);

    public async Task AddRoomTypeAsync(RoomType roomType, CancellationToken cancellationToken) =>
        await dbContext.RoomTypes.AddAsync(roomType, cancellationToken);

    public Task<bool> HasBookingsAsync(Guid hotelId, CancellationToken cancellationToken) =>
        dbContext.Bookings
            .AsNoTracking()
            .AnyAsync(booking => booking.RoomType.HotelId == hotelId, cancellationToken);

    public async Task<HotelSearchData> SearchAsync(
        HotelSearchCriteria criteria,
        CancellationToken cancellationToken)
    {
        bool hasDateRange = criteria.CheckIn.HasValue && criteria.CheckOut.HasValue;

        // Use a RepeatableRead MVCC snapshot so count, page items, and overlapping bookings
        // observe a consistent point-in-time view under concurrent booking traffic.
        await using IDbContextTransaction? snapshot =
            hasDateRange && dbContext.Database.CurrentTransaction is null
                ? await dbContext.Database.BeginTransactionAsync(IsolationLevel.RepeatableRead, cancellationToken)
                : null;

        IQueryable<Hotel> query = dbContext.Hotels.AsNoTracking();

        if (!string.IsNullOrWhiteSpace(criteria.City))
        {
            string cityFilter = criteria.City.Trim().ToLower();
            query = query.Where(hotel => hotel.City.ToLower().Contains(cityFilter));
        }

        if (hasDateRange)
        {
            DateOnly from = criteria.CheckIn!.Value;
            DateOnly to = criteria.CheckOut!.Value;

            query = query.Where(hotel => hotel.RoomTypes.Any(roomType =>
                roomType.Capacity >= criteria.Guests &&
                roomType.Count > 0 &&
                dbContext.Bookings.Count(booking =>
                    booking.RoomTypeId == roomType.Id &&
                    booking.Status != BookingStatus.Cancelled &&
                    booking.CheckIn <= from &&
                    from < booking.CheckOut) < roomType.Count &&
                !dbContext.Bookings.Any(start =>
                    start.RoomTypeId == roomType.Id &&
                    start.Status != BookingStatus.Cancelled &&
                    start.CheckIn > from &&
                    start.CheckIn < to &&
                    dbContext.Bookings.Count(booking =>
                        booking.RoomTypeId == roomType.Id &&
                        booking.Status != BookingStatus.Cancelled &&
                        booking.CheckIn <= start.CheckIn &&
                        start.CheckIn < booking.CheckOut) >= roomType.Count)));
        }
        else
        {
            query = query.Where(hotel => hotel.RoomTypes.Any(
                roomType => roomType.Capacity >= criteria.Guests && roomType.Count > 0));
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

        Dictionary<Guid, IReadOnlyList<DateRange>> bookingsByRoomType = new();
        if (hasDateRange && hotels.Count > 0)
        {
            DateOnly from = criteria.CheckIn!.Value;
            DateOnly to = criteria.CheckOut!.Value;
            List<Guid> roomTypeIds = hotels
                .SelectMany(hotel => hotel.RoomTypes.Select(roomType => roomType.Id))
                .ToList();

            var overlapping = await dbContext.Bookings
                .AsNoTracking()
                .Where(booking =>
                    roomTypeIds.Contains(booking.RoomTypeId) &&
                    booking.Status != BookingStatus.Cancelled &&
                    booking.CheckIn < to &&
                    booking.CheckOut > from)
                .Select(booking => new { booking.RoomTypeId, booking.CheckIn, booking.CheckOut })
                .ToListAsync(cancellationToken);

            bookingsByRoomType = overlapping
                .GroupBy(booking => booking.RoomTypeId)
                .ToDictionary(
                    group => group.Key,
                    group => (IReadOnlyList<DateRange>)group
                        .Select(booking => new DateRange(booking.CheckIn, booking.CheckOut))
                        .ToList());
        }

        if (snapshot is not null)
        {
            await snapshot.CommitAsync(cancellationToken);
        }

        return new HotelSearchData(hotels, totalCount, bookingsByRoomType);
    }
}
