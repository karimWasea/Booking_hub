using BookingHub.Modules.Search.Application.Abstractions;
using Microsoft.EntityFrameworkCore;

namespace BookingHub.Modules.Search.Infrastructure.Data.Repositories;

public sealed class SearchProjectionStore(SearchDbContext dbContext) : ISearchProjectionStore
{
    public Task UpsertHotelAsync(
        Guid hotelId,
        string name,
        string city,
        string address,
        int stars,
        string? description,
        CancellationToken cancellationToken = default) =>
        dbContext.Database.ExecuteSqlInterpolatedAsync(
            $"""
            INSERT INTO search.hotel_listings ("Id", "Name", "City", "Address", "Stars", "Description")
            VALUES ({hotelId}, {name}, {city}, {address}, {stars}, {description})
            ON CONFLICT ("Id") DO UPDATE SET
                "Name" = EXCLUDED."Name",
                "City" = EXCLUDED."City",
                "Address" = EXCLUDED."Address",
                "Stars" = EXCLUDED."Stars",
                "Description" = EXCLUDED."Description"
            """,
            cancellationToken);

    public Task DeleteHotelAsync(Guid hotelId, CancellationToken cancellationToken = default) =>
        dbContext.Database.ExecuteSqlInterpolatedAsync(
            $"""DELETE FROM search.hotel_listings WHERE "Id" = {hotelId}""",
            cancellationToken);

    public Task UpsertRoomTypeAsync(
        Guid roomTypeId,
        Guid hotelId,
        string name,
        int capacity,
        decimal pricePerNight,
        string currency,
        int count,
        CancellationToken cancellationToken = default) =>
        dbContext.Database.ExecuteSqlInterpolatedAsync(
            $"""
            INSERT INTO search.room_type_listings ("Id", "HotelId", "Name", "Capacity", "PricePerNight", "Currency", "Count")
            VALUES ({roomTypeId}, {hotelId}, {name}, {capacity}, {pricePerNight}, {currency}, {count})
            ON CONFLICT ("Id") DO UPDATE SET
                "Name" = EXCLUDED."Name",
                "Capacity" = EXCLUDED."Capacity",
                "PricePerNight" = EXCLUDED."PricePerNight",
                "Currency" = EXCLUDED."Currency",
                "Count" = EXCLUDED."Count"
            """,
            cancellationToken);

    public Task UpdateRoomTypePriceAsync(
        Guid roomTypeId,
        decimal newPrice,
        string currency,
        CancellationToken cancellationToken = default) =>
        dbContext.Database.ExecuteSqlInterpolatedAsync(
            $"""
            UPDATE search.room_type_listings
            SET "PricePerNight" = {newPrice}, "Currency" = {currency}
            WHERE "Id" = {roomTypeId}
            """,
            cancellationToken);

    public async Task AdjustReservedCountAsync(
        Guid roomTypeId,
        DateOnly checkIn,
        DateOnly checkOut,
        int delta,
        CancellationToken cancellationToken = default)
    {
        int initialValue = Math.Max(0, delta);

        for (DateOnly day = checkIn; day < checkOut; day = day.AddDays(1))
        {
            await dbContext.Database.ExecuteSqlInterpolatedAsync(
                $"""
                INSERT INTO search.room_availabilities ("RoomTypeId", "Date", "ReservedCount")
                VALUES ({roomTypeId}, {day}, {initialValue})
                ON CONFLICT ("RoomTypeId", "Date") DO UPDATE SET
                    "ReservedCount" = GREATEST(0, search.room_availabilities."ReservedCount" + {delta})
                """,
                cancellationToken);
        }
    }
}
