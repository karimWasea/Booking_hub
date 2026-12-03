using System.Net;
using System.Net.Http.Json;
using BookingHub.Modules.Booking.Contracts.Dtos;
using BookingHub.Modules.Catalog.Contracts.Dtos;
using BookingHub.Modules.Search.Contracts;
using BookingHub.Modules.Search.Contracts.Dtos;
using BookingHub.Modules.Search.Infrastructure.Data;
using BookingHub.Testing.Shared;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;

namespace Search.IntegrationTests;

public sealed class SearchModuleIntegrationTests(BookingApiFactory factory)
    : IClassFixture<BookingApiFactory>
{
    private readonly HttpClient _client = factory.CreateClient();

    [Fact]
    public void SearchDbContext_UsesIsolatedSearchSchema_AndHasNoPendingModelChanges()
    {
        using IServiceScope scope = factory.Services.CreateScope();
        SearchDbContext dbContext = scope.ServiceProvider.GetRequiredService<SearchDbContext>();

        dbContext.Database.HasPendingModelChanges().ShouldBeFalse();
        dbContext.Model.GetDefaultSchema().ShouldBe("search");
    }

    [Fact]
    public async Task IntegrationEvents_KeepSearchReadModelsAvailabilityAndHotelStatsInSync()
    {
        string city = $"SearchSync-{Guid.NewGuid():N}";
        HotelResponse hotel = await BookingTestHelpers.CreateHotelAsync(_client, city);
        RoomTypeResponse roomType = await BookingTestHelpers.CreateRoomTypeAsync(_client, hotel.Id, 150m, count: 2);

        DateOnly checkIn = BookingTestHelpers.NextDayOfWeek(DayOfWeek.Monday, minDaysAhead: 10);
        DateOnly checkOut = checkIn.AddDays(2); // 2 weekday nights = 300.00

        // Catalog events populated search.hotel_listings & search.room_type_listings
        PagedResponse<HotelSearchItemResponse> before =
            await BookingTestHelpers.SearchAsync(_client, city, checkIn, checkOut, guests: 2);
        AvailableRoomTypeResponse beforeRoom = before.Items
            .Single(h => h.Id == hotel.Id)
            .RoomTypes
            .Single(rt => rt.Id == roomType.Id);
        beforeRoom.AvailableCount.ShouldBe(2);
        beforeRoom.TotalPrice.ShouldBe(300m);

        // BookingCreatedIntegrationEvent decrements availability & increments search.hotel_stats
        HttpResponseMessage bookingResp = await BookingTestHelpers.PostBookingAsync(_client, roomType.Id, checkIn, checkOut, 2);
        bookingResp.StatusCode.ShouldBe(HttpStatusCode.Created);
        BookingResponse booking = (await bookingResp.Content.ReadFromJsonAsync<BookingResponse>(BookingApiFactory.JsonOptions))!;

        PagedResponse<HotelSearchItemResponse> afterBook =
            await BookingTestHelpers.SearchAsync(_client, city, checkIn, checkOut, guests: 2);
        afterBook.Items
            .Single(h => h.Id == hotel.Id)
            .RoomTypes
            .Single(rt => rt.Id == roomType.Id)
            .AvailableCount.ShouldBe(1);

        using (IServiceScope scope = factory.Services.CreateScope())
        {
            ISearchApi searchApi = scope.ServiceProvider.GetRequiredService<ISearchApi>();
            HotelStatsDto? stats = await searchApi.GetHotelStatsAsync(hotel.Id);
            stats.ShouldNotBeNull();
            stats.TotalBookings.ShouldBe(1);
            stats.TotalRevenue.ShouldBe(300m);
            stats.HotelName.ShouldBe(hotel.Name);
            stats.City.ShouldBe(city);
        }

        // BookingCancelledIntegrationEvent restores availability
        (await _client.PostAsync($"/bookings/{booking.Id}/cancel", null)).StatusCode.ShouldBe(HttpStatusCode.OK);

        PagedResponse<HotelSearchItemResponse> afterCancel =
            await BookingTestHelpers.SearchAsync(_client, city, checkIn, checkOut, guests: 2);
        afterCancel.Items
            .Single(h => h.Id == hotel.Id)
            .RoomTypes
            .Single(rt => rt.Id == roomType.Id)
            .AvailableCount.ShouldBe(2);
    }
}
