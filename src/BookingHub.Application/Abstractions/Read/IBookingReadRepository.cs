using BookingHub.Application.Dtos;

namespace BookingHub.Application.Abstractions.Read;

public sealed record BookingNotificationData(
    Guid BookingId,
    Guid HotelId,
    string HotelName,
    string HotelCity,
    string RoomTypeName,
    string GuestName,
    string GuestEmail,
    DateOnly CheckIn,
    DateOnly CheckOut,
    decimal TotalPrice,
    string Currency);

/// <summary>
/// Read side for booking queries and notification handlers. Uses no-tracking
/// projections so the write model is never loaded on the read path.
/// </summary>
public interface IBookingReadRepository
{
    Task<BookingResponse?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);

    Task<BookingNotificationData?> GetNotificationDataAsync(
        Guid id,
        CancellationToken cancellationToken = default);
}
