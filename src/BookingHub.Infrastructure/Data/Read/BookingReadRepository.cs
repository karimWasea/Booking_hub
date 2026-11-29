using BookingHub.Application.Abstractions.Read;
using BookingHub.Application.Dtos;
using BookingHub.Domain.Identifiers;
using Microsoft.EntityFrameworkCore;

namespace BookingHub.Infrastructure.Data.Read;

public sealed class BookingReadRepository(AppDbContext dbContext) : IBookingReadRepository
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
                b.RoomType.HotelId,
                HotelName = b.RoomType.Hotel.Name,
                b.RoomTypeId,
                RoomTypeName = b.RoomType.Name,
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
                row.Status,
                row.CreatedAtUtc,
                row.CancelledAtUtc,
                row.Currency,
                row.CancellationFee,
                row.ConfirmedAtUtc,
                row.CompletedAtUtc);
    }

    public async Task<BookingNotificationData?> GetNotificationDataAsync(
        Guid id,
        CancellationToken cancellationToken = default)
    {
        BookingId bookingId = BookingId.From(id);

        var row = await dbContext.Bookings
            .AsNoTracking()
            .Where(b => b.Id == bookingId)
            .Select(b => new
            {
                b.Id,
                b.RoomType.HotelId,
                HotelName = b.RoomType.Hotel.Name,
                HotelCity = b.RoomType.Hotel.Address.City,
                RoomTypeName = b.RoomType.Name,
                b.GuestName,
                b.GuestEmail,
                b.Stay.CheckIn,
                b.Stay.CheckOut,
                TotalPrice = b.TotalPrice.Amount,
                Currency = b.TotalPrice.Currency
            })
            .FirstOrDefaultAsync(cancellationToken);

        return row is null
            ? null
            : new BookingNotificationData(
                row.Id.Value,
                row.HotelId.Value,
                row.HotelName,
                row.HotelCity,
                row.RoomTypeName,
                row.GuestName,
                row.GuestEmail.Value,
                row.CheckIn,
                row.CheckOut,
                row.TotalPrice,
                row.Currency);
    }
}
