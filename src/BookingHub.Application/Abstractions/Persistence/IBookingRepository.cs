using BookingHub.Domain.Entities;
using BookingHub.Domain.Identifiers;

namespace BookingHub.Application.Abstractions.Persistence;

public interface IBookingRepository
{
    Task<Booking?> GetByIdNoTrackingAsync(BookingId id, CancellationToken cancellationToken);

    Task<Booking?> GetByIdAsync(BookingId id, CancellationToken cancellationToken);

    Task<RoomType?> GetRoomTypeWithHotelNoTrackingAsync(RoomTypeId roomTypeId, CancellationToken cancellationToken);

    Task AddAsync(Booking booking, CancellationToken cancellationToken);
}
