using BookingHub.Modules.Booking.Contracts.Events;
using BookingHub.Modules.Catalog.Contracts.Events;
using BookingHub.Modules.Search.Application.Abstractions;
using BookingHub.Modules.Search.Application.Consumers;
using BookingHub.Modules.Search.Application.Features.SearchHotels;
using BookingHub.Modules.Search.Contracts.Dtos;
using BookingHub.Modules.Search.Domain.Models;
using Microsoft.Extensions.Logging.Abstractions;
using Shouldly;

namespace Search.UnitTests;

public sealed class SearchModuleUnitTests
{
    private sealed class FakeProjectionStore : ISearchProjectionStore
    {
        public List<Guid> UpsertedHotels { get; } = [];
        public List<Guid> DeletedHotels { get; } = [];
        public List<(Guid RoomTypeId, int Delta)> AvailabilityAdjustments { get; } = [];

        public Task UpsertHotelAsync(Guid hotelId, string name, string city, string address, int stars, string? description, CancellationToken cancellationToken = default)
        {
            UpsertedHotels.Add(hotelId);
            return Task.CompletedTask;
        }

        public Task DeleteHotelAsync(Guid hotelId, CancellationToken cancellationToken = default)
        {
            DeletedHotels.Add(hotelId);
            return Task.CompletedTask;
        }

        public Task UpsertRoomTypeAsync(Guid roomTypeId, Guid hotelId, string name, int capacity, decimal pricePerNight, string currency, int count, CancellationToken cancellationToken = default) =>
            Task.CompletedTask;

        public Task UpdateRoomTypePriceAsync(Guid roomTypeId, decimal newPrice, string currency, CancellationToken cancellationToken = default) =>
            Task.CompletedTask;

        public Task AdjustReservedCountAsync(Guid roomTypeId, DateOnly checkIn, DateOnly checkOut, int delta, CancellationToken cancellationToken = default)
        {
            AvailabilityAdjustments.Add((roomTypeId, delta));
            return Task.CompletedTask;
        }
    }

    private sealed class FakeHotelStatsStore : IHotelStatsStore
    {
        public List<(Guid HotelId, decimal Revenue)> Increments { get; } = [];

        public Task IncrementAsync(Guid hotelId, string hotelName, string city, decimal revenue, string currency, DateTimeOffset bookedAtUtc, CancellationToken cancellationToken = default)
        {
            Increments.Add((hotelId, revenue));
            return Task.CompletedTask;
        }

        public Task UpdateHotelMetadataAsync(Guid hotelId, string hotelName, string city, DateTimeOffset updatedAtUtc, CancellationToken cancellationToken = default) =>
            Task.CompletedTask;

        public Task<HotelStatsDto?> GetByHotelIdAsync(Guid hotelId, CancellationToken cancellationToken = default) =>
            Task.FromResult<HotelStatsDto?>(null);
    }

    [Fact]
    public void StayPriceCalculator_AppliesTwentyPercentWeekendSurcharge()
    {
        // Fri 2026-12-11 (+20%=120) + Sat 2026-12-12 (+20%=120) + Sun 2026-12-13 (100) = 340
        decimal weekendTotal = StayPriceCalculator.CalculateTotalPrice(
            100m,
            new DateOnly(2026, 12, 11),
            new DateOnly(2026, 12, 14));

        weekendTotal.ShouldBe(340.00m);

        // Mon 2026-12-14 -> Thu 2026-12-17 = 3 weekday nights = 300
        decimal weekdayTotal = StayPriceCalculator.CalculateTotalPrice(
            100m,
            new DateOnly(2026, 12, 14),
            new DateOnly(2026, 12, 17));

        weekdayTotal.ShouldBe(300.00m);
    }

    [Fact]
    public async Task SearchCatalogEventsConsumer_HandlesCreateAndDelete()
    {
        FakeProjectionStore projection = new();
        FakeHotelStatsStore stats = new();
        SearchCatalogEventsConsumer consumer = new(projection, stats, NullLogger<SearchCatalogEventsConsumer>.Instance);

        Guid hotelId = Guid.CreateVersion7();
        await consumer.HandleAsync(new HotelCreatedIntegrationEvent(
            Guid.CreateVersion7(), DateTimeOffset.UtcNow, hotelId, "Nile Palace", "Cairo", "1 Corniche", 5, null));
        await consumer.HandleAsync(new HotelDeletedIntegrationEvent(
            Guid.CreateVersion7(), DateTimeOffset.UtcNow, hotelId));

        projection.UpsertedHotels.ShouldContain(hotelId);
        projection.DeletedHotels.ShouldContain(hotelId);
    }

    [Fact]
    public async Task SearchBookingEventsConsumer_UpdatesAvailabilityAndStats()
    {
        FakeProjectionStore projection = new();
        FakeHotelStatsStore stats = new();
        SearchBookingEventsConsumer consumer = new(projection, stats, NullLogger<SearchBookingEventsConsumer>.Instance);

        Guid hotelId = Guid.CreateVersion7();
        Guid roomTypeId = Guid.CreateVersion7();

        await consumer.HandleAsync(new BookingCreatedIntegrationEvent(
            Guid.CreateVersion7(), DateTimeOffset.UtcNow, Guid.CreateVersion7(),
            hotelId, "Nile Palace", "Cairo", roomTypeId, "Suite",
            "Alice", "alice@example.com", new DateOnly(2026, 12, 14), new DateOnly(2026, 12, 16), 300m, "USD"));

        await consumer.HandleAsync(new BookingCancelledIntegrationEvent(
            Guid.CreateVersion7(), DateTimeOffset.UtcNow, Guid.CreateVersion7(),
            hotelId, "Nile Palace", roomTypeId, "Suite",
            "Alice", "alice@example.com", new DateOnly(2026, 12, 14), new DateOnly(2026, 12, 16), 0m, "USD"));

        projection.AvailabilityAdjustments.ShouldBe([(roomTypeId, 1), (roomTypeId, -1)]);
        stats.Increments.ShouldBe([(hotelId, 300m)]);
    }

    [Fact]
    public void SearchHotelsQueryValidator_RequiresPairedDates()
    {
        SearchHotelsQueryValidator validator = new(TimeProvider.System);
        var result = validator.Validate(new SearchHotelsQuery(
            "Cairo",
            DateOnly.FromDateTime(DateTime.UtcNow).AddDays(5),
            null,
            2,
            1,
            10));

        result.IsValid.ShouldBeFalse();
    }
}
