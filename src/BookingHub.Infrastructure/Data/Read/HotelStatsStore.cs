using BookingHub.Application.Abstractions.Persistence;
using Microsoft.EntityFrameworkCore;

namespace BookingHub.Infrastructure.Data.Read;

public sealed class HotelStatsStore(AppDbContext dbContext) : IHotelStatsStore
{
    public async Task IncrementAsync(
        Guid hotelId,
        string hotelName,
        string city,
        decimal revenue,
        string currency,
        DateTimeOffset bookedAtUtc,
        CancellationToken cancellationToken = default)
    {
        DateTimeOffset utcBookedAt = bookedAtUtc.ToUniversalTime();

        await dbContext.Database.ExecuteSqlInterpolatedAsync(
            $"""
            INSERT INTO hotel_stats ("HotelId", "HotelName", "City", "TotalBookings", "TotalRevenue", "Currency", "LastBookedAtUtc", "UpdatedAtUtc")
            VALUES ({hotelId}, {hotelName}, {city}, 1, {revenue}, {currency}, {utcBookedAt}, {utcBookedAt})
            ON CONFLICT ("HotelId") DO UPDATE SET
                "HotelName" = EXCLUDED."HotelName",
                "City" = EXCLUDED."City",
                "TotalBookings" = hotel_stats."TotalBookings" + 1,
                "TotalRevenue" = hotel_stats."TotalRevenue" + EXCLUDED."TotalRevenue",
                "Currency" = EXCLUDED."Currency",
                "LastBookedAtUtc" = GREATEST(hotel_stats."LastBookedAtUtc", EXCLUDED."LastBookedAtUtc"),
                "UpdatedAtUtc" = EXCLUDED."UpdatedAtUtc"
            """,
            cancellationToken);
    }
}
