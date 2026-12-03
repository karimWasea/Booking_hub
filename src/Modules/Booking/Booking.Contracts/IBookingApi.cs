namespace BookingHub.Modules.Booking.Contracts;

public interface IBookingApi
{
    Task<bool> HasBookingsForHotelAsync(
        Guid hotelId,
        CancellationToken cancellationToken = default);
}
