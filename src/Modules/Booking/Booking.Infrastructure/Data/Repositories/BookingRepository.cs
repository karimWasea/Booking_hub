using BookingHub.Modules.Booking.Application.Abstractions;
using BookingHub.Modules.Booking.Domain.Identifiers;
using Microsoft.EntityFrameworkCore;
using BookingEntity = BookingHub.Modules.Booking.Domain.Entities.Booking;

namespace BookingHub.Modules.Booking.Infrastructure.Data.Repositories;

public sealed class BookingRepository(BookingDbContext dbContext) : IBookingRepository
{
    public Task<BookingEntity?> GetByIdAsync(BookingId id, CancellationToken cancellationToken = default) =>
        dbContext.Bookings.FirstOrDefaultAsync(b => b.Id == id, cancellationToken);

    public async Task AddAsync(BookingEntity booking, CancellationToken cancellationToken = default) =>
        await dbContext.Bookings.AddAsync(booking, cancellationToken);
}
