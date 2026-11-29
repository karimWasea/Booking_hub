using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using BookingHub.Application.Dtos;
using BookingHub.Domain.Entities;
using BookingHub.Infrastructure.Data;
using BookingHub.Infrastructure.Data.ReadModels;
using DotNet.Testcontainers.Containers;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;

namespace BookingHub.IntegrationTests;

[Trait("Category", "E2E")]
public sealed class EndToEndTests(BookingApiFactory factory) : IClassFixture<BookingApiFactory>
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() }
    };

    private readonly HttpClient _client = factory.CreateClient();

    [Fact]
    public async Task E2E_FullGuestAndAdminJourney_SearchBookCancelRebookComplete()
    {
        string city = $"E2ECity-{Guid.NewGuid():N}";
        string initialHotelName = $"Grand Oasis {Guid.NewGuid():N}";

        // 1. Admin creates a hotel via /api/* SPA prefix.
        HttpResponseMessage createHotelResponse = await _client.PostAsJsonAsync("/api/hotels", new
        {
            name = initialHotelName,
            city,
            address = "100 Corniche El Nil",
            stars = 4,
            description = "End-to-end journey hotel."
        });
        createHotelResponse.StatusCode.ShouldBe(HttpStatusCode.Created);
        createHotelResponse.Headers.Location.ShouldNotBeNull();
        HotelResponse hotel = (await createHotelResponse.Content.ReadFromJsonAsync<HotelResponse>(JsonOptions))!;
        createHotelResponse.Headers.Location.OriginalString.ShouldBe($"/hotels/{hotel.Id}");

        // 2. Admin adds a single-unit room type ($100/night).
        HttpResponseMessage addRoomResponse = await _client.PostAsJsonAsync($"/api/hotels/{hotel.Id}/room-types", new
        {
            name = "Executive Suite",
            capacity = 2,
            pricePerNight = 100.00m,
            count = 1
        });
        addRoomResponse.StatusCode.ShouldBe(HttpStatusCode.Created);
        RoomTypeResponse roomType = (await addRoomResponse.Content.ReadFromJsonAsync<RoomTypeResponse>(JsonOptions))!;

        // 3. Verify hotel via GET /api/hotels/{id} (warms Redis HybridCache).
        HttpResponseMessage warmCacheGet = await _client.GetAsync($"/api/hotels/{hotel.Id}");
        warmCacheGet.StatusCode.ShouldBe(HttpStatusCode.OK);
        HotelResponse warmHotel = (await warmCacheGet.Content.ReadFromJsonAsync<HotelResponse>(JsonOptions))!;
        warmHotel.Name.ShouldBe(initialHotelName);

        ExecResult cachedKeys = await factory.ExecuteRedisCommandAsync("redis-cli", "KEYS", $"*{hotel.Id:D}*");
        cachedKeys.ExitCode.ShouldBe(0L);
        cachedKeys.Stdout.ShouldContain(hotel.Id.ToString("D"));

        // 4. Admin updates hotel name -> cache invalidated; subsequent GET returns updated name.
        string renamedHotelName = $"Royal Oasis {Guid.NewGuid():N}";
        HttpResponseMessage updateHotelResponse = await _client.PutAsJsonAsync($"/api/hotels/{hotel.Id}", new
        {
            name = renamedHotelName,
            city,
            address = "100 Corniche El Nil",
            stars = 5,
            description = "Upgraded to 5 stars."
        });
        updateHotelResponse.StatusCode.ShouldBe(HttpStatusCode.OK);

        HttpResponseMessage postUpdateGet = await _client.GetAsync($"/api/hotels/{hotel.Id}");
        postUpdateGet.StatusCode.ShouldBe(HttpStatusCode.OK);
        HotelResponse refreshedHotel = (await postUpdateGet.Content.ReadFromJsonAsync<HotelResponse>(JsonOptions))!;
        refreshedHotel.Name.ShouldBe(renamedHotelName);
        refreshedHotel.Stars.ShouldBe(5);

        // 5. Guest searches with weekend dates (Fri -> Mon, > 48h out): Fri 120 + Sat 120 + Sun 100 = 340.00.
        DateOnly checkIn = NextDayOfWeek(DayOfWeek.Friday, minDaysAhead: 10);
        DateOnly checkOut = checkIn.AddDays(3);

        PagedResponse<HotelSearchItemResponse> searchBefore = await SearchViaApiPrefixAsync(city, checkIn, checkOut, guests: 2);
        HotelSearchItemResponse foundHotelBefore = searchBefore.Items.Single(h => h.Id == hotel.Id);
        foundHotelBefore.Name.ShouldBe(renamedHotelName);
        AvailableRoomTypeResponse foundRoomBefore = foundHotelBefore.RoomTypes.Single(rt => rt.Id == roomType.Id);
        foundRoomBefore.AvailableCount.ShouldBe(1);
        foundRoomBefore.TotalPrice.ShouldBe(340.00m);

        // 6. First guest books via POST /api/bookings.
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
        BookingResponse firstBooking = (await firstBookingResponse.Content.ReadFromJsonAsync<BookingResponse>(JsonOptions))!;
        firstBookingResponse.Headers.Location.ShouldNotBeNull();
        firstBookingResponse.Headers.Location.OriginalString.ShouldBe($"/bookings/{firstBooking.Id}");
        firstBooking.TotalPrice.ShouldBe(340.00m);
        firstBooking.Status.ShouldBe(BookingStatus.Confirmed);
        firstBooking.HotelName.ShouldBe(renamedHotelName);

        // 7. Verify GET /api/bookings/{id} & hotel_stats incremented via BookingCreatedNotification handler.
        HttpResponseMessage getBooking1 = await _client.GetAsync($"/api/bookings/{firstBooking.Id}");
        getBooking1.StatusCode.ShouldBe(HttpStatusCode.OK);
        BookingResponse fetchedBooking1 = (await getBooking1.Content.ReadFromJsonAsync<BookingResponse>(JsonOptions))!;
        fetchedBooking1.Id.ShouldBe(firstBooking.Id);
        fetchedBooking1.TotalPrice.ShouldBe(340.00m);

        HotelStats statsAfterFirst = await GetHotelStatsAsync(hotel.Id);
        statsAfterFirst.TotalBookings.ShouldBe(1);
        statsAfterFirst.TotalRevenue.ShouldBe(340.00m);

        // Sold-out room disappears from search.
        PagedResponse<HotelSearchItemResponse> searchWhileBooked = await SearchViaApiPrefixAsync(city, checkIn, checkOut, guests: 2);
        searchWhileBooked.Items.ShouldNotContain(h => h.Id == hotel.Id);

        // 8. First guest cancels (> 48h out -> free cancellation) and availability is restored.
        HttpResponseMessage cancelResponse = await _client.PostAsync($"/api/bookings/{firstBooking.Id}/cancel", null);
        cancelResponse.StatusCode.ShouldBe(HttpStatusCode.OK);
        BookingResponse cancelledBooking = (await cancelResponse.Content.ReadFromJsonAsync<BookingResponse>(JsonOptions))!;
        cancelledBooking.Status.ShouldBe(BookingStatus.Cancelled);
        cancelledBooking.CancellationFee.ShouldBe(0m);
        cancelledBooking.CancelledAtUtc.ShouldNotBeNull();

        PagedResponse<HotelSearchItemResponse> searchAfterCancel = await SearchViaApiPrefixAsync(city, checkIn, checkOut, guests: 2);
        searchAfterCancel.Items
            .Single(h => h.Id == hotel.Id)
            .RoomTypes
            .Single(rt => rt.Id == roomType.Id)
            .AvailableCount.ShouldBe(1);

        // 9. Admin changes room price to $150/night (Fri 180 + Sat 180 + Sun 150 = 510.00).
        HttpResponseMessage priceChangeResponse = await _client.PatchAsJsonAsync(
            $"/api/hotels/{hotel.Id}/room-types/{roomType.Id}/price",
            new { pricePerNight = 150.00m });
        priceChangeResponse.StatusCode.ShouldBe(HttpStatusCode.OK);
        RoomTypeResponse repriced = (await priceChangeResponse.Content.ReadFromJsonAsync<RoomTypeResponse>(JsonOptions))!;
        repriced.PricePerNight.ShouldBe(150.00m);

        // 10. Second guest books at the new price and verifies hotel_stats accumulates both bookings.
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
        BookingResponse secondBooking = (await secondBookingResponse.Content.ReadFromJsonAsync<BookingResponse>(JsonOptions))!;
        secondBooking.TotalPrice.ShouldBe(510.00m);
        secondBooking.Status.ShouldBe(BookingStatus.Confirmed);

        HotelStats statsAfterSecond = await GetHotelStatsAsync(hotel.Id);
        statsAfterSecond.TotalBookings.ShouldBe(2);
        statsAfterSecond.TotalRevenue.ShouldBe(850.00m);

        // 11. Complete the second booking.
        HttpResponseMessage completeResponse = await _client.PostAsync($"/api/bookings/{secondBooking.Id}/complete", null);
        completeResponse.StatusCode.ShouldBe(HttpStatusCode.OK);
        BookingResponse completedBooking = (await completeResponse.Content.ReadFromJsonAsync<BookingResponse>(JsonOptions))!;
        completedBooking.Status.ShouldBe(BookingStatus.Completed);
        completedBooking.CompletedAtUtc.ShouldNotBeNull();

        // 12. Cancelling a completed booking returns 409 Conflict with errorCode.
        HttpResponseMessage cancelCompletedResponse = await _client.PostAsync($"/api/bookings/{secondBooking.Id}/cancel", null);
        cancelCompletedResponse.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        ProblemDetails? cancelProblem = await cancelCompletedResponse.Content.ReadFromJsonAsync<ProblemDetails>(JsonOptions);
        cancelProblem.ShouldNotBeNull();
        cancelProblem.Extensions.ShouldContainKey("errorCode");

        // 13. Deleting a hotel that has bookings returns 409 Conflict with errorCode.
        HttpResponseMessage deleteHotelResponse = await _client.DeleteAsync($"/api/hotels/{hotel.Id}");
        deleteHotelResponse.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        ProblemDetails? deleteProblem = await deleteHotelResponse.Content.ReadFromJsonAsync<ProblemDetails>(JsonOptions);
        deleteProblem.ShouldNotBeNull();
        deleteProblem.Extensions.ShouldContainKey("errorCode");
    }

    [Fact]
    public async Task E2E_HealthAndValidationContracts_ReturnRfc7807ProblemDetails()
    {
        // Health checks
        HttpResponseMessage live = await _client.GetAsync("/health/live");
        live.StatusCode.ShouldBe(HttpStatusCode.OK);

        HttpResponseMessage ready = await _client.GetAsync("/health/ready");
        ready.StatusCode.ShouldBe(HttpStatusCode.OK);

        // Invalid booking command payload rejected by ValidationBehavior with RFC 7807 ValidationProblemDetails
        DateOnly yesterday = DateOnly.FromDateTime(DateTime.UtcNow).AddDays(-1);
        HttpResponseMessage invalidBookingResponse = await _client.PostAsJsonAsync("/api/bookings", new
        {
            roomTypeId = Guid.Empty,
            guestName = "",
            guestEmail = "invalid-email",
            checkIn = yesterday,
            checkOut = yesterday,
            guests = 0
        });
        invalidBookingResponse.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        invalidBookingResponse.Content.Headers.ContentType!.MediaType.ShouldBe("application/problem+json");

        ValidationProblemDetails? bookingValidation =
            await invalidBookingResponse.Content.ReadFromJsonAsync<ValidationProblemDetails>(JsonOptions);
        bookingValidation.ShouldNotBeNull();
        bookingValidation.Extensions.ShouldContainKey("errorCode");
        bookingValidation.Extensions["errorCode"]?.ToString().ShouldBe("Validation.Failed");
        bookingValidation.Extensions.ShouldContainKey("traceId");
        bookingValidation.Errors.ShouldContainKey("RoomTypeId");
        bookingValidation.Errors.ShouldContainKey("GuestName");
        bookingValidation.Errors.ShouldContainKey("GuestEmail");
        bookingValidation.Errors.ShouldContainKey("CheckIn");
        bookingValidation.Errors.ShouldContainKey("CheckOut");
        bookingValidation.Errors.ShouldContainKey("Guests");

        // Nonexistent booking -> 404 ProblemDetails with errorCode & traceId
        HttpResponseMessage missingBooking = await _client.GetAsync($"/api/bookings/{Guid.NewGuid()}");
        missingBooking.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        missingBooking.Content.Headers.ContentType!.MediaType.ShouldBe("application/problem+json");
        ProblemDetails? missingBookingProblem =
            await missingBooking.Content.ReadFromJsonAsync<ProblemDetails>(JsonOptions);
        missingBookingProblem.ShouldNotBeNull();
        missingBookingProblem.Extensions.ShouldContainKey("errorCode");
        missingBookingProblem.Extensions.ShouldContainKey("traceId");

        // Nonexistent hotel -> 404 ProblemDetails with errorCode & traceId
        HttpResponseMessage missingHotel = await _client.GetAsync($"/api/hotels/{Guid.NewGuid()}");
        missingHotel.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        missingHotel.Content.Headers.ContentType!.MediaType.ShouldBe("application/problem+json");
        ProblemDetails? missingHotelProblem =
            await missingHotel.Content.ReadFromJsonAsync<ProblemDetails>(JsonOptions);
        missingHotelProblem.ShouldNotBeNull();
        missingHotelProblem.Extensions.ShouldContainKey("errorCode");
        missingHotelProblem.Extensions.ShouldContainKey("traceId");
    }

    [Fact]
    public async Task E2E_UnusedHotelLifecycle_CreateCacheDelete_ClearsCacheAndReturnsNotFound()
    {
        string city = $"E2EDelete-{Guid.NewGuid():N}";
        HttpResponseMessage createResponse = await _client.PostAsJsonAsync("/api/hotels", new
        {
            name = $"Temporary Inn {Guid.NewGuid():N}",
            city,
            address = "7 Delete Blvd",
            stars = 3,
            description = "Created to verify delete cache invalidation."
        });
        createResponse.StatusCode.ShouldBe(HttpStatusCode.Created);
        HotelResponse hotel = (await createResponse.Content.ReadFromJsonAsync<HotelResponse>(JsonOptions))!;

        // Warm cache
        (await _client.GetAsync($"/api/hotels/{hotel.Id}")).StatusCode.ShouldBe(HttpStatusCode.OK);

        // Delete unused hotel -> 204 NoContent and invalidates cache
        HttpResponseMessage deleteResponse = await _client.DeleteAsync($"/api/hotels/{hotel.Id}");
        deleteResponse.StatusCode.ShouldBe(HttpStatusCode.NoContent);

        // Immediately querying the deleted hotel must return 404 (not a stale cached hit)
        HttpResponseMessage afterDeleteGet = await _client.GetAsync($"/api/hotels/{hotel.Id}");
        afterDeleteGet.StatusCode.ShouldBe(HttpStatusCode.NotFound);

        // Hotel is also excluded from GET /api/hotels
        IReadOnlyList<HotelResponse> allHotels =
            (await _client.GetFromJsonAsync<IReadOnlyList<HotelResponse>>("/api/hotels", JsonOptions))!;
        allHotels.ShouldNotContain(h => h.Id == hotel.Id);
    }

    private async Task<PagedResponse<HotelSearchItemResponse>> SearchViaApiPrefixAsync(
        string city,
        DateOnly checkIn,
        DateOnly checkOut,
        int guests)
    {
        string url =
            $"/api/hotels/search?city={Uri.EscapeDataString(city)}&checkIn={checkIn:yyyy-MM-dd}&checkOut={checkOut:yyyy-MM-dd}&guests={guests}&page=1&pageSize=10";

        HttpResponseMessage response = await _client.GetAsync(url);
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        return (await response.Content.ReadFromJsonAsync<PagedResponse<HotelSearchItemResponse>>(JsonOptions))!;
    }

    private async Task<HotelStats> GetHotelStatsAsync(Guid hotelId)
    {
        using IServiceScope scope = factory.Services.CreateScope();
        AppDbContext dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        HotelStats? stats = await dbContext.HotelStats
            .AsNoTracking()
            .SingleOrDefaultAsync(s => s.HotelId == hotelId);

        stats.ShouldNotBeNull();
        return stats;
    }

    private static DateOnly NextDayOfWeek(DayOfWeek targetDay, int minDaysAhead = 7)
    {
        DateOnly date = DateOnly.FromDateTime(DateTime.UtcNow).AddDays(minDaysAhead);
        int offset = ((int)targetDay - (int)date.DayOfWeek + 7) % 7;
        return date.AddDays(offset);
    }
}
