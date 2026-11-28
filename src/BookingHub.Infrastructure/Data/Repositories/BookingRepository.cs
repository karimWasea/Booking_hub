using BookingHub.Application.Abstractions.Persistence;
using BookingHub.Domain.Entities;
using BookingHub.Domain.ValueObjects;
using Microsoft.EntityFrameworkCore;

namespace BookingHub.Infrastructure.Data.Repositories;

public sealed class BookingRepository(AppDbContext dbContext) : IBookingRepository
{
    public Task<Booking?> GetByIdNoTrackingAsync(Guid id, CancellationToken cancellationToken) =>
        dbContext.Bookings
            .AsNoTracking()
            .Include(booking => booking.RoomType)
            .ThenInclude(roomType => roomType.Hotel)
            .FirstOrDefaultAsync(booking => booking.Id == id, cancellationToken);

    public Task<Booking?> GetForCancellationAsync(Guid id, CancellationToken cancellationToken) =>
        dbContext.Bookings
            .FromSqlInterpolated($"SELECT * FROM bookings WHERE \"Id\" = {id} FOR UPDATE")
            .Include(booking => booking.RoomType)
            .ThenInclude(roomType => roomType.Hotel)
            .OrderBy(booking => booking.Id)
            .FirstOrDefaultAsync(cancellationToken);

    public Task<RoomType?> GetRoomTypeForUpdateAsync(
        Guid roomTypeId,
        CancellationToken cancellationToken) =>
        dbContext.RoomTypes
            .FromSqlInterpolated($"SELECT * FROM room_types WHERE \"Id\" = {roomTypeId} FOR UPDATE")
            .Include(roomType => roomType.Hotel)
            .OrderBy(roomType => roomType.Id)
            .FirstOrDefaultAsync(cancellationToken);

    public async Task<IReadOnlyList<DateRange>> GetOverlappingBookingsAsync(
        Guid roomTypeId,
        DateOnly checkIn,
        DateOnly checkOut,
        CancellationToken cancellationToken)
    {
        var rows = await dbContext.Bookings
            .AsNoTracking()
            .Where(booking =>
                booking.RoomTypeId == roomTypeId &&
                booking.Status != BookingStatus.Cancelled &&
                booking.CheckIn < checkOut &&
                booking.CheckOut > checkIn)
            .Select(booking => new { booking.CheckIn, booking.CheckOut })
            .ToListAsync(cancellationToken);

        return rows
            .Select(row => new DateRange(row.CheckIn, row.CheckOut))
            .ToList();
    }

    public async Task AddAsync(Booking booking, CancellationToken cancellationToken) =>
        await dbContext.Bookings.AddAsync(booking, cancellationToken);
}
