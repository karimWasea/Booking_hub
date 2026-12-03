using System.Net;
using System.Net.Http.Json;
using BookingHub.Modules.Booking.Contracts.Dtos;
using BookingHub.Modules.Catalog.Contracts.Dtos;
using BookingHub.Modules.Notifications.Contracts;
using BookingHub.Modules.Search.Contracts;
using BookingHub.Modules.Search.Contracts.Dtos;
using BookingHub.Testing.Shared;
using DotNet.Testcontainers.Containers;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;

namespace BookingHub.IntegrationTests;

[Trait("Category", "E2E")]
public sealed class EndToEndTests(BookingApiFactory factory) : IClassFixture<BookingApiFactory>
{
    private readonly HttpClient _client = factory.CreateClient();

    [Fact]
    public async Task E2E_FullModularMonolithJourney_CatalogSearchBookingNotifications()
    {
        string city = $"E2ECity-{Guid.NewGuid():N}";
        string initialHotelName = $"Grand Oasis {Guid.NewGuid():N}";

        // 1. Catalog: create hotel via /api/* SPA prefix
        HttpResponseMessage createHotelResponse = await _client.PostAsJsonAsync("/api/hotels", new
        {
            name = initialHotelName,
            city,
            address = "100 Corniche El Nil",
            stars = 4,
            description = "End-to-end modular monolith hotel."
        });
        createHotelResponse.StatusCode.ShouldBe(HttpStatusCode.Created);
        HotelResponse hotel = (await createHotelResponse.Content.ReadFromJsonAsync<HotelResponse>(BookingApiFactory.JsonOptions))!;
        createHotelResponse.Headers.Location!.OriginalString.ShouldBe($"/hotels/{hotel.Id}");

        // 2. Catalog: add room type ($100/night, count 1)
        HttpResponseMessage addRoomResponse = await _client.PostAsJsonAsync($"/api/hotels/{hotel.Id}/room-types", new
        {
            name = "Executive Suite",
            capacity = 2,
            pricePerNight = 100.00m,
            count = 1
        });
        addRoomResponse.StatusCode.ShouldBe(HttpStatusCode.Created);
        RoomTypeResponse roomType = (await addRoomResponse.Content.ReadFromJsonAsync<RoomTypeResponse>(BookingApiFactory.JsonOptions))!;

        // 3. Catalog: warm Redis HybridCache then update hotel -> invalidates cache & syncs Search
        (await _client.GetAsync($"/api/hotels/{hotel.Id}")).StatusCode.ShouldBe(HttpStatusCode.OK);
        ExecResult cachedKeys = await factory.ExecuteRedisCommandAsync("redis-cli", "KEYS", $"*{hotel.Id:D}*");
        cachedKeys.ExitCode.ShouldBe(0L);
        cachedKeys.Stdout.ShouldContain(hotel.Id.ToString("D"));

        string renamedHotelName = $"Royal Oasis {Guid.NewGuid():N}";
        (await _client.PutAsJsonAsync($"/api/hotels/{hotel.Id}", new
        {
            name = renamedHotelName,
            city,
            address = "100 Corniche El Nil",
            stars = 5,
            description = "Upgraded to 5 stars."
        })).StatusCode.ShouldBe(HttpStatusCode.OK);

        HotelResponse refreshed = (await _client.GetFromJsonAsync<HotelResponse>(
            $"/api/hotels/{hotel.Id}", BookingApiFactory.JsonOptions))!;
        refreshed.Name.ShouldBe(renamedHotelName);

        // 4. Search: weekend dates (Fri 120 + Sat 120 + Sun 100 = 340.00) served from search schema
        DateOnly checkIn = BookingTestHelpers.NextDayOfWeek(DayOfWeek.Friday, minDaysAhead: 10);
        DateOnly checkOut = checkIn.AddDays(3);

        PagedResponse<HotelSearchItemResponse> searchBefore =
            await BookingTestHelpers.SearchAsync(_client, city, checkIn, checkOut, guests: 2, routePrefix: "/api");
        HotelSearchItemResponse foundHotelBefore = searchBefore.Items.Single(h => h.Id == hotel.Id);
        foundHotelBefore.Name.ShouldBe(renamedHotelName);
        AvailableRoomTypeResponse foundRoomBefore = foundHotelBefore.RoomTypes.Single(rt => rt.Id == roomType.Id);
        foundRoomBefore.AvailableCount.ShouldBe(1);
        foundRoomBefore.TotalPrice.ShouldBe(340.00m);

        // 5. Booking: create booking via ICatalogApi -> reserves RoomInventory -> emits events
        HttpResponseMessage firstBookingResponse = await _client.PostAsJsonAsync("/api/bookings", new
        {
            roomTypeId = roomType.Id,
            guestName = "Alice Traveler",
            guestEmail = "alice@example.com",
            checkIn,
            checkOut,
            guests = 2
        });
        firstBookingResponse.StatusCode.ShouldBe(HttpStatusCode.Created);
        BookingResponse firstBooking = (await firstBookingResponse.Content.ReadFromJsonAsync<BookingResponse>(BookingApiFactory.JsonOptions))!;
        firstBooking.TotalPrice.ShouldBe(340.00m);
        firstBooking.Status.ShouldBe(BookingStatusDto.Confirmed);
        firstBooking.HotelName.ShouldBe(renamedHotelName);

        // Verify Search stats + Notifications delivery via contracts
        using (IServiceScope scope = factory.Services.CreateScope())
        {
            ISearchApi searchApi = scope.ServiceProvider.GetRequiredService<ISearchApi>();
            HotelStatsDto? stats = await searchApi.GetHotelStatsAsync(hotel.Id);
            stats.ShouldNotBeNull();
            stats.TotalBookings.ShouldBe(1);
            stats.TotalRevenue.ShouldBe(340.00m);

            INotificationsApi notificationsApi = scope.ServiceProvider.GetRequiredService<INotificationsApi>();
            IReadOnlyList<NotificationDeliveryDto> deliveries =
                await notificationsApi.GetDeliveriesForBookingAsync(firstBooking.Id);
            deliveries.ShouldHaveSingleItem().NotificationType.ShouldBe("BookingConfirmation");
        }

        // Sold-out room disappears from search
        PagedResponse<HotelSearchItemResponse> searchWhileBooked =
            await BookingTestHelpers.SearchAsync(_client, city, checkIn, checkOut, guests: 2, routePrefix: "/api");
        searchWhileBooked.Items.ShouldNotContain(h => h.Id == hotel.Id);

        // 6. Cancel -> restores Search availability & logs cancellation notification
        HttpResponseMessage cancelResponse = await _client.PostAsync($"/api/bookings/{firstBooking.Id}/cancel", null);
        cancelResponse.StatusCode.ShouldBe(HttpStatusCode.OK);
        BookingResponse cancelled = (await cancelResponse.Content.ReadFromJsonAsync<BookingResponse>(BookingApiFactory.JsonOptions))!;
        cancelled.Status.ShouldBe(BookingStatusDto.Cancelled);
        cancelled.CancellationFee.ShouldBe(0m);

        PagedResponse<HotelSearchItemResponse> searchAfterCancel =
            await BookingTestHelpers.SearchAsync(_client, city, checkIn, checkOut, guests: 2, routePrefix: "/api");
        searchAfterCancel.Items
            .Single(h => h.Id == hotel.Id)
            .RoomTypes
            .Single(rt => rt.Id == roomType.Id)
            .AvailableCount.ShouldBe(1);

        // 7. Reprice in Catalog -> propagates to Search -> new booking uses new price -> Complete
        (await _client.PatchAsJsonAsync(
            $"/api/hotels/{hotel.Id}/room-types/{roomType.Id}/price",
            new { pricePerNight = 150.00m })).StatusCode.ShouldBe(HttpStatusCode.OK);

        HttpResponseMessage secondBookingResponse = await _client.PostAsJsonAsync("/api/bookings", new
        {
            roomTypeId = roomType.Id,
            guestName = "Bob Explorer",
            guestEmail = "bob@example.com",
            checkIn,
            checkOut,
            guests = 2
        });
        secondBookingResponse.StatusCode.ShouldBe(HttpStatusCode.Created);
        BookingResponse secondBooking = (await secondBookingResponse.Content.ReadFromJsonAsync<BookingResponse>(BookingApiFactory.JsonOptions))!;
        secondBooking.TotalPrice.ShouldBe(510.00m);

        (await _client.PostAsync($"/api/bookings/{secondBooking.Id}/complete", null)).StatusCode.ShouldBe(HttpStatusCode.OK);
        (await _client.PostAsync($"/api/bookings/{secondBooking.Id}/cancel", null)).StatusCode.ShouldBe(HttpStatusCode.Conflict);

        // 8. Catalog delete blocked via IBookingApi contract guard
        HttpResponseMessage deleteHotelResponse = await _client.DeleteAsync($"/api/hotels/{hotel.Id}");
        deleteHotelResponse.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        ProblemDetails? deleteProblem = await deleteHotelResponse.Content.ReadFromJsonAsync<ProblemDetails>(BookingApiFactory.JsonOptions);
        deleteProblem.ShouldNotBeNull();
        deleteProblem.Extensions.ShouldContainKey("errorCode");
    }

    [Fact]
    public async Task E2E_ValidationAndNotFoundContracts_ReturnRfc7807ProblemDetails()
    {
        DateOnly yesterday = DateOnly.FromDateTime(DateTime.UtcNow).AddDays(-1);
        HttpResponseMessage invalidBooking = await _client.PostAsJsonAsync("/api/bookings", new
        {
            roomTypeId = Guid.Empty,
            guestName = "",
            guestEmail = "invalid-email",
            checkIn = yesterday,
            checkOut = yesterday,
            guests = 0
        });
        invalidBooking.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        invalidBooking.Content.Headers.ContentType!.MediaType.ShouldBe("application/problem+json");

        ValidationProblemDetails? problem =
            await invalidBooking.Content.ReadFromJsonAsync<ValidationProblemDetails>(BookingApiFactory.JsonOptions);
        problem.ShouldNotBeNull();
        problem.Extensions.ShouldContainKey("errorCode");
        problem.Extensions.ShouldContainKey("traceId");

        HttpResponseMessage missingHotel = await _client.GetAsync($"/api/hotels/{Guid.NewGuid()}");
        missingHotel.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        missingHotel.Content.Headers.ContentType!.MediaType.ShouldBe("application/problem+json");
    }

    [Fact]
    public async Task E2E_DeleteUnusedHotel_ClearsCacheAndRemovesFromSearch()
    {
        string city = $"E2EDelete-{Guid.NewGuid():N}";
        HotelResponse hotel = await BookingTestHelpers.CreateHotelAsync(_client, city);
        await BookingTestHelpers.CreateRoomTypeAsync(_client, hotel.Id, 100m, 1);

        (await _client.GetAsync($"/api/hotels/{hotel.Id}")).StatusCode.ShouldBe(HttpStatusCode.OK);
        (await _client.DeleteAsync($"/api/hotels/{hotel.Id}")).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await _client.GetAsync($"/api/hotels/{hotel.Id}")).StatusCode.ShouldBe(HttpStatusCode.NotFound);

        DateOnly checkIn = BookingTestHelpers.NextDayOfWeek(DayOfWeek.Monday, minDaysAhead: 10);
        PagedResponse<HotelSearchItemResponse> search =
            await BookingTestHelpers.SearchAsync(_client, city, checkIn, checkIn.AddDays(2), 1, "/api");
        search.Items.ShouldNotContain(h => h.Id == hotel.Id);
    }
}
