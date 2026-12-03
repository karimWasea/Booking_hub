using BookingHub.Modules.Booking.Application.Abstractions;
using BookingHub.Modules.Booking.Contracts;

namespace BookingHub.Modules.Booking.Application.Services;

public sealed class BookingApi(IBookingReadRepository bookings) : IBookingApi
{
    public Task<bool> HasBookingsForHotelAsync(
        Guid hotelId,
        CancellationToken cancellationToken = default) =>
        bookings.HasBookingsForHotelAsync(hotelId, cancellationToken);
}
