namespace BookingHub.Application.Abstractions.Persistence;

/// <summary>
/// Write port for the denormalized HotelStats read table. Implementations must
/// increment atomically because several bookings can be confirmed concurrently.
/// </summary>
public interface IHotelStatsStore
{
    Task IncrementAsync(
        Guid hotelId,
        string hotelName,
        string city,
        decimal revenue,
        string currency,
        DateTimeOffset bookedAtUtc,
        CancellationToken cancellationToken = default);
}
