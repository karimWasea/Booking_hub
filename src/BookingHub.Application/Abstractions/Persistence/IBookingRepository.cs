using BookingHub.Domain.Entities;
using BookingHub.Domain.ValueObjects;

namespace BookingHub.Application.Abstractions.Persistence;

public interface IBookingRepository
{
    Task<Booking?> GetByIdNoTrackingAsync(Guid id, CancellationToken cancellationToken);

    Task<Booking?> GetForCancellationAsync(Guid id, CancellationToken cancellationToken);

    Task<RoomType?> GetRoomTypeForUpdateAsync(Guid roomTypeId, CancellationToken cancellationToken);

    Task<IReadOnlyList<DateRange>> GetOverlappingBookingsAsync(
        Guid roomTypeId,
        DateOnly checkIn,
        DateOnly checkOut,
        CancellationToken cancellationToken);

    Task AddAsync(Booking booking, CancellationToken cancellationToken);
}
