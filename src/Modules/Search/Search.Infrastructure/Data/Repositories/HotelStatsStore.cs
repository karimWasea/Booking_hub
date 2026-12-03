using BookingHub.Modules.Search.Application.Abstractions;
using BookingHub.Modules.Search.Contracts.Dtos;
using Microsoft.EntityFrameworkCore;

namespace BookingHub.Modules.Search.Infrastructure.Data.Repositories;

public sealed class HotelStatsStore(SearchDbContext dbContext) : IHotelStatsStore
{
    public Task IncrementAsync(
        Guid hotelId,
        string hotelName,
        string city,
        decimal revenue,
        string currency,
        DateTimeOffset bookedAtUtc,
        CancellationToken cancellationToken = default)
    {
        DateTimeOffset utcBookedAt = bookedAtUtc.ToUniversalTime();

        return dbContext.Database.ExecuteSqlInterpolatedAsync(
            $"""
            INSERT INTO search.hotel_stats ("HotelId", "HotelName", "City", "TotalBookings", "TotalRevenue", "Currency", "LastBookedAtUtc", "UpdatedAtUtc")
            VALUES ({hotelId}, {hotelName}, {city}, 1, {revenue}, {currency}, {utcBookedAt}, {utcBookedAt})
            ON CONFLICT ("HotelId") DO UPDATE SET
                "HotelName" = EXCLUDED."HotelName",
                "City" = EXCLUDED."City",
                "TotalBookings" = search.hotel_stats."TotalBookings" + 1,
                "TotalRevenue" = search.hotel_stats."TotalRevenue" + EXCLUDED."TotalRevenue",
                "Currency" = EXCLUDED."Currency",
                "LastBookedAtUtc" = GREATEST(search.hotel_stats."LastBookedAtUtc", EXCLUDED."LastBookedAtUtc"),
                "UpdatedAtUtc" = EXCLUDED."UpdatedAtUtc"
            """,
            cancellationToken);
    }

    public Task UpdateHotelMetadataAsync(
        Guid hotelId,
        string hotelName,
        string city,
        DateTimeOffset updatedAtUtc,
        CancellationToken cancellationToken = default) =>
        dbContext.Database.ExecuteSqlInterpolatedAsync(
            $"""
            UPDATE search.hotel_stats
            SET "HotelName" = {hotelName}, "City" = {city}, "UpdatedAtUtc" = {updatedAtUtc.ToUniversalTime()}
            WHERE "HotelId" = {hotelId}
            """,
            cancellationToken);

    public Task<HotelStatsDto?> GetByHotelIdAsync(
        Guid hotelId,
        CancellationToken cancellationToken = default) =>
        dbContext.HotelStats
            .AsNoTracking()
            .Where(s => s.HotelId == hotelId)
            .Select(s => new HotelStatsDto(
                s.HotelId,
                s.HotelName,
                s.City,
                s.TotalBookings,
                s.TotalRevenue,
                s.Currency,
                s.LastBookedAtUtc,
                s.UpdatedAtUtc))
            .FirstOrDefaultAsync(cancellationToken);
}
