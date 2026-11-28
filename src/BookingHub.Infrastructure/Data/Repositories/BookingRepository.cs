using BookingHub.Application.Abstractions.Persistence;
using BookingHub.Domain.Entities;
using BookingHub.Domain.Identifiers;
using Microsoft.EntityFrameworkCore;

namespace BookingHub.Infrastructure.Data.Repositories;

public sealed class BookingRepository(AppDbContext dbContext) : IBookingRepository
{
    public Task<Booking?> GetByIdNoTrackingAsync(BookingId id, CancellationToken cancellationToken = default) =>
        dbContext.Bookings
            .AsNoTracking()
            .Include(booking => booking.RoomType)
            .ThenInclude(roomType => roomType.Hotel)
            .FirstOrDefaultAsync(booking => booking.Id == id, cancellationToken);

    public Task<Booking?> GetByIdAsync(BookingId id, CancellationToken cancellationToken = default) =>
        dbContext.Bookings
            .Include(booking => booking.RoomType)
            .ThenInclude(roomType => roomType.Hotel)
            .FirstOrDefaultAsync(booking => booking.Id == id, cancellationToken);

    public Task<RoomType?> GetRoomTypeWithHotelNoTrackingAsync(
        RoomTypeId roomTypeId,
        CancellationToken cancellationToken = default) =>
        dbContext.RoomTypes
            .AsNoTracking()
            .Include(roomType => roomType.Hotel)
            .FirstOrDefaultAsync(roomType => roomType.Id == roomTypeId, cancellationToken);

    public async Task AddAsync(Booking booking, CancellationToken cancellationToken = default) =>
        await dbContext.Bookings.AddAsync(booking, cancellationToken);
}
