using BookingHub.Modules.Booking.Application.Abstractions;
using BookingHub.Modules.Booking.Contracts.Dtos;
using BookingHub.Modules.Booking.Domain.Identifiers;
using Microsoft.EntityFrameworkCore;

namespace BookingHub.Modules.Booking.Infrastructure.Data.Repositories;

public sealed class BookingReadRepository(BookingDbContext dbContext) : IBookingReadRepository
{
    public async Task<BookingResponse?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
    {
        BookingId bookingId = BookingId.From(id);

        var row = await dbContext.Bookings
            .AsNoTracking()
            .Where(b => b.Id == bookingId)
            .Select(b => new
            {
                b.Id,
                b.HotelId,
                b.HotelName,
                b.RoomTypeId,
                b.RoomTypeName,
                b.GuestName,
                b.GuestEmail,
                b.Stay.CheckIn,
                b.Stay.CheckOut,
                b.Guests,
                TotalPrice = b.TotalPrice.Amount,
                Currency = b.TotalPrice.Currency,
                b.Status,
                b.CreatedAtUtc,
                b.CancelledAtUtc,
                CancellationFee = b.CancellationFee != null ? (decimal?)b.CancellationFee.Amount : null,
                b.ConfirmedAtUtc,
                b.CompletedAtUtc
            })
            .FirstOrDefaultAsync(cancellationToken);

        return row is null
            ? null
            : new BookingResponse(
                row.Id.Value,
                row.HotelId.Value,
                row.HotelName,
                row.RoomTypeId.Value,
                row.RoomTypeName,
                row.GuestName,
                row.GuestEmail.Value,
                row.CheckIn,
                row.CheckOut,
                row.CheckOut.DayNumber - row.CheckIn.DayNumber,
                row.Guests,
                row.TotalPrice,
                (BookingStatusDto)row.Status,
                row.CreatedAtUtc,
                row.CancelledAtUtc,
                row.Currency,
                row.CancellationFee,
                row.ConfirmedAtUtc,
                row.CompletedAtUtc);
    }

    public Task<bool> HasBookingsForHotelAsync(Guid hotelId, CancellationToken cancellationToken = default)
    {
        HotelRefId hid = HotelRefId.From(hotelId);
        return dbContext.Bookings
            .AsNoTracking()
            .AnyAsync(b => b.HotelId == hid, cancellationToken);
    }
}
