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

public sealed class BookingApiTests(BookingApiFactory factory) : IClassFixture<BookingApiFactory>
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() }
    };

    private readonly HttpClient _client = factory.CreateClient();

    [Fact]
    public async Task HealthEndpoints_AreHealthy()
    {
        HttpResponseMessage live = await _client.GetAsync("/health/live");
        live.StatusCode.ShouldBe(HttpStatusCode.OK);

        HttpResponseMessage ready = await _client.GetAsync("/health/ready");
        ready.StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Fact]
    public async Task ApiPrefixRewrite_ForwardsApiPrefixedRoutes()
    {
        string city = $"ApiPrefix-{Guid.NewGuid():N}";
        HttpResponseMessage createHotelResponse = await _client.PostAsJsonAsync("/api/hotels", new
        {
            name = $"Prefix Hotel {Guid.NewGuid():N}",
            city,
            address = "10 Corniche El Nil",
            stars = 4,
            description = "Created via /api prefix."
        });
        createHotelResponse.StatusCode.ShouldBe(HttpStatusCode.Created);
        HotelResponse hotel = (await createHotelResponse.Content.ReadFromJsonAsync<HotelResponse>(JsonOptions))!;

        HttpResponseMessage getDirect = await _client.GetAsync($"/hotels/{hotel.Id}");
        getDirect.StatusCode.ShouldBe(HttpStatusCode.OK);

        HttpResponseMessage getPrefixed = await _client.GetAsync($"/api/hotels/{hotel.Id}");
        getPrefixed.StatusCode.ShouldBe(HttpStatusCode.OK);
        HotelResponse fetched = (await getPrefixed.Content.ReadFromJsonAsync<HotelResponse>(JsonOptions))!;
        fetched.Id.ShouldBe(hotel.Id);
    }

    [Fact]
    public async Task FullFlow_CreateHotel_Search_Book_Cancel()
    {
        string city = $"Testville-{Guid.NewGuid():N}";
        HotelResponse hotel = await CreateHotelAsync(city);
        RoomTypeResponse roomType = await CreateRoomTypeAsync(hotel.Id, pricePerNight: 150.00m, count: 2);

        // Deterministic Mon -> Thu stay (Mon, Tue, Wed = 3 weekday nights, > 48h before check-in).
        DateOnly checkIn = NextDayOfWeek(DayOfWeek.Monday, minDaysAhead: 10);
        DateOnly checkOut = checkIn.AddDays(3);

        PagedResponse<HotelSearchItemResponse> searchBefore = await SearchAsync(city, checkIn, checkOut, guests: 2);
        AvailableRoomTypeResponse foundBefore = searchBefore.Items
            .Single(item => item.Id == hotel.Id)
            .RoomTypes
            .Single(rt => rt.Id == roomType.Id);
        foundBefore.AvailableCount.ShouldBe(2);
        foundBefore.TotalPrice.ShouldBe(450.00m);

        HttpResponseMessage bookingResponse = await PostBookingAsync(roomType.Id, checkIn, checkOut, guests: 2);
        bookingResponse.StatusCode.ShouldBe(HttpStatusCode.Created);

        BookingResponse booking =
            (await bookingResponse.Content.ReadFromJsonAsync<BookingResponse>(JsonOptions))!;
        booking.TotalPrice.ShouldBe(450.00m);
        booking.Currency.ShouldBe("USD");
        booking.Nights.ShouldBe(3);
        booking.Status.ShouldBe(BookingStatus.Confirmed);
        booking.ConfirmedAtUtc.ShouldNotBeNull();
        booking.CancellationFee.ShouldBeNull();

        PagedResponse<HotelSearchItemResponse> searchAfterBook = await SearchAsync(city, checkIn, checkOut, guests: 2);
        AvailableRoomTypeResponse foundAfterBook = searchAfterBook.Items
            .Single(item => item.Id == hotel.Id)
            .RoomTypes
            .Single(rt => rt.Id == roomType.Id);
        foundAfterBook.AvailableCount.ShouldBe(1);

        HttpResponseMessage getResponse = await _client.GetAsync($"/bookings/{booking.Id}");
        getResponse.StatusCode.ShouldBe(HttpStatusCode.OK);

        HttpResponseMessage cancelResponse = await _client.PostAsync($"/bookings/{booking.Id}/cancel", null);
        cancelResponse.StatusCode.ShouldBe(HttpStatusCode.OK);

        BookingResponse cancelled =
            (await cancelResponse.Content.ReadFromJsonAsync<BookingResponse>(JsonOptions))!;
        cancelled.Status.ShouldBe(BookingStatus.Cancelled);
        cancelled.CancelledAtUtc.ShouldNotBeNull();
        cancelled.CancellationFee.ShouldBe(0m);

        PagedResponse<HotelSearchItemResponse> searchAfterCancel = await SearchAsync(city, checkIn, checkOut, guests: 2);
        AvailableRoomTypeResponse foundAfterCancel = searchAfterCancel.Items
            .Single(item => item.Id == hotel.Id)
            .RoomTypes
            .Single(rt => rt.Id == roomType.Id);
        foundAfterCancel.AvailableCount.ShouldBe(2);
    }

    [Fact]
    public async Task CreateBooking_TwentyParallelRequestsForLastRoom_ExactlyOneSucceeds()
    {
        string city = $"Concurrent-{Guid.NewGuid():N}";
        HotelResponse hotel = await CreateHotelAsync(city);
        RoomTypeResponse roomType = await CreateRoomTypeAsync(hotel.Id, pricePerNight: 200.00m, count: 1);

        DateOnly checkIn = NextDayOfWeek(DayOfWeek.Monday, minDaysAhead: 14);
        DateOnly checkOut = checkIn.AddDays(2);

        Task<HttpResponseMessage>[] tasks = Enumerable.Range(0, 20)
            .Select(_ => PostBookingAsync(roomType.Id, checkIn, checkOut, guests: 2))
            .ToArray();

        HttpResponseMessage[] responses = await Task.WhenAll(tasks);

        responses.Count(r => r.StatusCode == HttpStatusCode.Created).ShouldBe(1);
        responses.Count(r => r.StatusCode == HttpStatusCode.Conflict).ShouldBe(19);

        PagedResponse<HotelSearchItemResponse> searchAfter = await SearchAsync(city, checkIn, checkOut, guests: 2);
        searchAfter.Items.ShouldNotContain(item => item.Id == hotel.Id);
    }

    [Fact]
    public async Task WeekendPricing_AppliesTwentyPercentSurchargeOnFridayAndSaturdayNights()
    {
        string city = $"Weekend-{Guid.NewGuid():N}";
        HotelResponse hotel = await CreateHotelAsync(city);
        RoomTypeResponse roomType = await CreateRoomTypeAsync(hotel.Id, pricePerNight: 100.00m, count: 2);

        // Mon -> Thu (Mon, Tue, Wed = 3 regular nights -> 300.00)
        DateOnly weekdayCheckIn = NextDayOfWeek(DayOfWeek.Monday, minDaysAhead: 10);
        DateOnly weekdayCheckOut = weekdayCheckIn.AddDays(3);

        PagedResponse<HotelSearchItemResponse> weekdaySearch =
            await SearchAsync(city, weekdayCheckIn, weekdayCheckOut, guests: 2);
        weekdaySearch.Items
            .Single(item => item.Id == hotel.Id)
            .RoomTypes
            .Single(rt => rt.Id == roomType.Id)
            .TotalPrice.ShouldBe(300.00m);

        HttpResponseMessage weekdayBookingResponse =
            await PostBookingAsync(roomType.Id, weekdayCheckIn, weekdayCheckOut, guests: 2);
        weekdayBookingResponse.StatusCode.ShouldBe(HttpStatusCode.Created);
        BookingResponse weekdayBooking =
            (await weekdayBookingResponse.Content.ReadFromJsonAsync<BookingResponse>(JsonOptions))!;
        weekdayBooking.TotalPrice.ShouldBe(300.00m);

        // Fri -> Mon (Fri +20% = 120, Sat +20% = 120, Sun regular = 100 -> 340.00)
        DateOnly weekendCheckIn = NextDayOfWeek(DayOfWeek.Friday, minDaysAhead: 10);
        DateOnly weekendCheckOut = weekendCheckIn.AddDays(3);

        PagedResponse<HotelSearchItemResponse> weekendSearch =
            await SearchAsync(city, weekendCheckIn, weekendCheckOut, guests: 2);
        weekendSearch.Items
            .Single(item => item.Id == hotel.Id)
            .RoomTypes
            .Single(rt => rt.Id == roomType.Id)
            .TotalPrice.ShouldBe(340.00m);

        HttpResponseMessage weekendBookingResponse =
            await PostBookingAsync(roomType.Id, weekendCheckIn, weekendCheckOut, guests: 2);
        weekendBookingResponse.StatusCode.ShouldBe(HttpStatusCode.Created);
        BookingResponse weekendBooking =
            (await weekendBookingResponse.Content.ReadFromJsonAsync<BookingResponse>(JsonOptions))!;
        weekendBooking.TotalPrice.ShouldBe(340.00m);
    }

    [Fact]
    public async Task ChangeRoomTypePrice_UpdatesPrice_AndValidatesErrors()
    {
        HotelResponse hotel = await CreateHotelAsync($"PriceChange-{Guid.NewGuid():N}");
        RoomTypeResponse roomType = await CreateRoomTypeAsync(hotel.Id, pricePerNight: 150.00m, count: 3);

        HttpResponseMessage patchResponse = await _client.PatchAsJsonAsync(
            $"/hotels/{hotel.Id}/room-types/{roomType.Id}/price",
            new { pricePerNight = 225.50m });
        patchResponse.StatusCode.ShouldBe(HttpStatusCode.OK);

        RoomTypeResponse updated = (await patchResponse.Content.ReadFromJsonAsync<RoomTypeResponse>(JsonOptions))!;
        updated.Id.ShouldBe(roomType.Id);
        updated.PricePerNight.ShouldBe(225.50m);

        HttpResponseMessage listResponse = await _client.GetAsync($"/hotels/{hotel.Id}/room-types");
        listResponse.StatusCode.ShouldBe(HttpStatusCode.OK);
        IReadOnlyList<RoomTypeResponse> roomTypes =
            (await listResponse.Content.ReadFromJsonAsync<IReadOnlyList<RoomTypeResponse>>(JsonOptions))!;
        roomTypes.Single(rt => rt.Id == roomType.Id).PricePerNight.ShouldBe(225.50m);

        HttpResponseMessage invalidPriceResponse = await _client.PatchAsJsonAsync(
            $"/hotels/{hotel.Id}/room-types/{roomType.Id}/price",
            new { pricePerNight = 0m });
        invalidPriceResponse.StatusCode.ShouldBe(HttpStatusCode.BadRequest);

        HttpResponseMessage missingRoomTypeResponse = await _client.PatchAsJsonAsync(
            $"/hotels/{hotel.Id}/room-types/{Guid.NewGuid()}/price",
            new { pricePerNight = 199.00m });
        missingRoomTypeResponse.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        ProblemDetails? missingProblem =
            await missingRoomTypeResponse.Content.ReadFromJsonAsync<ProblemDetails>(JsonOptions);
        missingProblem.ShouldNotBeNull();
        missingProblem.Extensions.ShouldContainKey("errorCode");
    }

    [Fact]
    public async Task CompleteBooking_TransitionsToCompleted_AndRejectsCancellation()
    {
        string city = $"Complete-{Guid.NewGuid():N}";
        HotelResponse hotel = await CreateHotelAsync(city);
        RoomTypeResponse roomType = await CreateRoomTypeAsync(hotel.Id, pricePerNight: 140.00m, count: 1);

        DateOnly checkIn = NextDayOfWeek(DayOfWeek.Monday, minDaysAhead: 10);
        DateOnly checkOut = checkIn.AddDays(2);

        HttpResponseMessage createdResponse = await PostBookingAsync(roomType.Id, checkIn, checkOut, guests: 1);
        createdResponse.StatusCode.ShouldBe(HttpStatusCode.Created);
        BookingResponse created = (await createdResponse.Content.ReadFromJsonAsync<BookingResponse>(JsonOptions))!;

        HttpResponseMessage completeResponse = await _client.PostAsync($"/bookings/{created.Id}/complete", null);
        completeResponse.StatusCode.ShouldBe(HttpStatusCode.OK);
        BookingResponse completed = (await completeResponse.Content.ReadFromJsonAsync<BookingResponse>(JsonOptions))!;
        completed.Status.ShouldBe(BookingStatus.Completed);
        completed.CompletedAtUtc.ShouldNotBeNull();

        HttpResponseMessage cancelCompleted = await _client.PostAsync($"/bookings/{created.Id}/cancel", null);
        cancelCompleted.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        ProblemDetails? problem = await cancelCompleted.Content.ReadFromJsonAsync<ProblemDetails>(JsonOptions);
        problem.ShouldNotBeNull();
        problem.Extensions.ShouldContainKey("errorCode");

        HttpResponseMessage completeMissing = await _client.PostAsync($"/bookings/{Guid.NewGuid()}/complete", null);
        completeMissing.StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task CancelBooking_ComputesFeeByWindow_AndRestoresSearchAvailability()
    {
        string city = $"CancelFee-{Guid.NewGuid():N}";
        HotelResponse hotel = await CreateHotelAsync(city);
        RoomTypeResponse roomType = await CreateRoomTypeAsync(hotel.Id, pricePerNight: 180.00m, count: 1);

        // Case 1: > 48h before check-in -> free cancellation (fee == 0) and room returns to search.
        DateOnly farCheckIn = NextDayOfWeek(DayOfWeek.Monday, minDaysAhead: 8);
        DateOnly farCheckOut = farCheckIn.AddDays(2);

        HttpResponseMessage farBookingResponse = await PostBookingAsync(roomType.Id, farCheckIn, farCheckOut, guests: 2);
        farBookingResponse.StatusCode.ShouldBe(HttpStatusCode.Created);
        BookingResponse farBooking =
            (await farBookingResponse.Content.ReadFromJsonAsync<BookingResponse>(JsonOptions))!;

        PagedResponse<HotelSearchItemResponse> whileBooked = await SearchAsync(city, farCheckIn, farCheckOut, guests: 2);
        whileBooked.Items.ShouldNotContain(item => item.Id == hotel.Id);

        HttpResponseMessage freeCancelResponse = await _client.PostAsync($"/bookings/{farBooking.Id}/cancel", null);
        freeCancelResponse.StatusCode.ShouldBe(HttpStatusCode.OK);
        BookingResponse freeCancelled =
            (await freeCancelResponse.Content.ReadFromJsonAsync<BookingResponse>(JsonOptions))!;
        freeCancelled.Status.ShouldBe(BookingStatus.Cancelled);
        freeCancelled.CancellationFee.ShouldBe(0m);

        PagedResponse<HotelSearchItemResponse> afterFreeCancel =
            await SearchAsync(city, farCheckIn, farCheckOut, guests: 2);
        afterFreeCancel.Items
            .Single(item => item.Id == hotel.Id)
            .RoomTypes
            .Single(rt => rt.Id == roomType.Id)
            .AvailableCount.ShouldBe(1);

        // Case 2: Within 48h before check-in (checkIn = tomorrow) -> 1-night fee (180.00) and room returns to search.
        DateOnly nearCheckIn = DateOnly.FromDateTime(DateTime.UtcNow).AddDays(1);
        DateOnly nearCheckOut = nearCheckIn.AddDays(2);

        HttpResponseMessage nearBookingResponse =
            await PostBookingAsync(roomType.Id, nearCheckIn, nearCheckOut, guests: 2);
        nearBookingResponse.StatusCode.ShouldBe(HttpStatusCode.Created);
        BookingResponse nearBooking =
            (await nearBookingResponse.Content.ReadFromJsonAsync<BookingResponse>(JsonOptions))!;

        HttpResponseMessage lateCancelResponse = await _client.PostAsync($"/bookings/{nearBooking.Id}/cancel", null);
        lateCancelResponse.StatusCode.ShouldBe(HttpStatusCode.OK);
        BookingResponse lateCancelled =
            (await lateCancelResponse.Content.ReadFromJsonAsync<BookingResponse>(JsonOptions))!;
        lateCancelled.Status.ShouldBe(BookingStatus.Cancelled);
        lateCancelled.CancellationFee.ShouldBe(180.00m);

        PagedResponse<HotelSearchItemResponse> afterLateCancel =
            await SearchAsync(city, nearCheckIn, nearCheckOut, guests: 2);
        afterLateCancel.Items
            .Single(item => item.Id == hotel.Id)
            .RoomTypes
            .Single(rt => rt.Id == roomType.Id)
            .AvailableCount.ShouldBe(1);
    }

    [Fact]
    public async Task CancelBooking_Twice_ReturnsConflict()
    {
        string city = $"DoubleCancel-{Guid.NewGuid():N}";
        HotelResponse hotel = await CreateHotelAsync(city);
        RoomTypeResponse roomType = await CreateRoomTypeAsync(hotel.Id, pricePerNight: 120.00m, count: 1);

        DateOnly checkIn = NextDayOfWeek(DayOfWeek.Monday, minDaysAhead: 12);
        DateOnly checkOut = checkIn.AddDays(2);

        HttpResponseMessage createdResponse = await PostBookingAsync(roomType.Id, checkIn, checkOut, guests: 1);
        createdResponse.StatusCode.ShouldBe(HttpStatusCode.Created);
        BookingResponse booking =
            (await createdResponse.Content.ReadFromJsonAsync<BookingResponse>(JsonOptions))!;

        HttpResponseMessage firstCancel = await _client.PostAsync($"/bookings/{booking.Id}/cancel", null);
        firstCancel.StatusCode.ShouldBe(HttpStatusCode.OK);

        HttpResponseMessage secondCancel = await _client.PostAsync($"/bookings/{booking.Id}/cancel", null);
        secondCancel.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        ProblemDetails? problem = await secondCancel.Content.ReadFromJsonAsync<ProblemDetails>(JsonOptions);
        problem.ShouldNotBeNull();
        problem.Extensions.ShouldContainKey("errorCode");
    }

    [Fact]
    public async Task DeleteHotel_ReturnsNoContentWhenUnused_AndConflictWhenBookingsExist()
    {
        HotelResponse unusedHotel = await CreateHotelAsync($"Unused-{Guid.NewGuid():N}");
        await CreateRoomTypeAsync(unusedHotel.Id, pricePerNight: 90.00m, count: 2);

        HttpResponseMessage deleteUnused = await _client.DeleteAsync($"/hotels/{unusedHotel.Id}");
        deleteUnused.StatusCode.ShouldBe(HttpStatusCode.NoContent);

        HttpResponseMessage getDeleted = await _client.GetAsync($"/hotels/{unusedHotel.Id}");
        getDeleted.StatusCode.ShouldBe(HttpStatusCode.NotFound);

        HotelResponse bookedHotel = await CreateHotelAsync($"Booked-{Guid.NewGuid():N}");
        RoomTypeResponse roomType = await CreateRoomTypeAsync(bookedHotel.Id, pricePerNight: 110.00m, count: 1);
        DateOnly checkIn = NextDayOfWeek(DayOfWeek.Monday, minDaysAhead: 14);
        HttpResponseMessage booked = await PostBookingAsync(roomType.Id, checkIn, checkIn.AddDays(2), guests: 1);
        booked.StatusCode.ShouldBe(HttpStatusCode.Created);

        HttpResponseMessage deleteBooked = await _client.DeleteAsync($"/hotels/{bookedHotel.Id}");
        deleteBooked.StatusCode.ShouldBe(HttpStatusCode.Conflict);
    }

    [Fact]
    public async Task CreateRoomType_WithCaseInsensitiveDuplicateName_ReturnsConflict()
    {
        HotelResponse hotel = await CreateHotelAsync($"DupRoom-{Guid.NewGuid():N}");
        await CreateRoomTypeAsync(hotel.Id, pricePerNight: 150.00m, count: 2, name: "Deluxe Double");

        HttpResponseMessage duplicate = await _client.PostAsJsonAsync($"/hotels/{hotel.Id}/room-types", new
        {
            name = "deluxe double",
            capacity = 2,
            pricePerNight = 160.00m,
            count = 1
        });

        duplicate.StatusCode.ShouldBe(HttpStatusCode.Conflict);
    }

    [Fact]
    public async Task UpdateHotel_UpdatesProperties_AndReturnsNotFoundForUnknownId()
    {
        HotelResponse hotel = await CreateHotelAsync($"Update-{Guid.NewGuid():N}");

        HttpResponseMessage updateResponse = await _client.PutAsJsonAsync($"/hotels/{hotel.Id}", new
        {
            name = "Updated Palace",
            city = hotel.City,
            address = "99 New Corniche",
            stars = 5,
            description = "Renovated"
        });
        updateResponse.StatusCode.ShouldBe(HttpStatusCode.OK);
        HotelResponse updated = (await updateResponse.Content.ReadFromJsonAsync<HotelResponse>(JsonOptions))!;
        updated.Name.ShouldBe("Updated Palace");
        updated.Stars.ShouldBe(5);

        HttpResponseMessage missingResponse = await _client.PutAsJsonAsync($"/hotels/{Guid.NewGuid()}", new
        {
            name = "Ghost Hotel",
            city = "Cairo",
            address = "Nowhere",
            stars = 3
        });
        missingResponse.StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task CreateHotel_WithInvalidStars_ReturnsValidationProblem()
    {
        HttpResponseMessage response = await _client.PostAsJsonAsync("/hotels", new
        {
            name = "Invalid Stars Hotel",
            city = "Cairo",
            address = "1 Test Street",
            stars = 6,
            description = "Should fail validation"
        });

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);

        ValidationProblemDetails? problem =
            await response.Content.ReadFromJsonAsync<ValidationProblemDetails>(JsonOptions);
        problem.ShouldNotBeNull();
        problem.Errors.ShouldContainKey("Stars");
    }

    [Fact]
    public async Task CreateBooking_WithUnknownRoomType_ReturnsNotFound()
    {
        DateOnly checkIn = NextDayOfWeek(DayOfWeek.Monday, minDaysAhead: 10);
        DateOnly checkOut = checkIn.AddDays(2);

        HttpResponseMessage response = await PostBookingAsync(Guid.NewGuid(), checkIn, checkOut, guests: 1);

        response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task CreateBooking_ExceedingMaxNights_ReturnsValidationProblem()
    {
        string city = $"LongStay-{Guid.NewGuid():N}";
        HotelResponse hotel = await CreateHotelAsync(city);
        RoomTypeResponse roomType = await CreateRoomTypeAsync(hotel.Id, pricePerNight: 100.00m, count: 1);

        DateOnly checkIn = NextDayOfWeek(DayOfWeek.Monday, minDaysAhead: 10);
        DateOnly checkOut = checkIn.AddDays(31);

        HttpResponseMessage response = await PostBookingAsync(roomType.Id, checkIn, checkOut, guests: 1);

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);

        ValidationProblemDetails? problem =
            await response.Content.ReadFromJsonAsync<ValidationProblemDetails>(JsonOptions);
        problem.ShouldNotBeNull();
        problem.Errors.ShouldContainKey("CheckOut");
    }

    [Fact]
    public async Task CreateBooking_UpdatesHotelStatsReadTable()
    {
        string city = $"StatsCity-{Guid.NewGuid():N}";
        HotelResponse hotel = await CreateHotelAsync(city);
        RoomTypeResponse roomType = await CreateRoomTypeAsync(hotel.Id, pricePerNight: 150.00m, count: 3);

        DateOnly checkIn1 = NextDayOfWeek(DayOfWeek.Monday, minDaysAhead: 10);
        DateOnly checkOut1 = checkIn1.AddDays(2); // 2 weekday nights = 300.00
        HttpResponseMessage booking1Response = await PostBookingAsync(roomType.Id, checkIn1, checkOut1, guests: 2);
        booking1Response.StatusCode.ShouldBe(HttpStatusCode.Created);
        BookingResponse booking1 = (await booking1Response.Content.ReadFromJsonAsync<BookingResponse>(JsonOptions))!;

        DateOnly checkIn2 = NextDayOfWeek(DayOfWeek.Monday, minDaysAhead: 17);
        DateOnly checkOut2 = checkIn2.AddDays(3); // 3 weekday nights = 450.00
        HttpResponseMessage booking2Response = await PostBookingAsync(roomType.Id, checkIn2, checkOut2, guests: 2);
        booking2Response.StatusCode.ShouldBe(HttpStatusCode.Created);
        BookingResponse booking2 = (await booking2Response.Content.ReadFromJsonAsync<BookingResponse>(JsonOptions))!;

        using IServiceScope scope = factory.Services.CreateScope();
        AppDbContext dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        HotelStats? stats = await dbContext.HotelStats
            .AsNoTracking()
            .SingleOrDefaultAsync(s => s.HotelId == hotel.Id);

        stats.ShouldNotBeNull();
        stats.TotalBookings.ShouldBe(2);
        stats.TotalRevenue.ShouldBe(booking1.TotalPrice + booking2.TotalPrice);
        stats.HotelName.ShouldBe(hotel.Name);
        stats.City.ShouldBe(hotel.City);
        stats.Currency.ShouldBe("USD");
    }

    [Fact]
    public async Task GetHotelById_CachesInRedis_AndInvalidatesOnUpdate()
    {
        string city = $"CacheCity-{Guid.NewGuid():N}";
        HotelResponse hotel = await CreateHotelAsync(city);

        // Warm cache via GET /hotels/{id}
        HttpResponseMessage initialGet = await _client.GetAsync($"/hotels/{hotel.Id}");
        initialGet.StatusCode.ShouldBe(HttpStatusCode.OK);
        HotelResponse initialDto = (await initialGet.Content.ReadFromJsonAsync<HotelResponse>(JsonOptions))!;
        initialDto.Name.ShouldBe(hotel.Name);

        // Confirm Redis actually holds the distributed L2 cache entry for this hotel.
        ExecResult redisKeys = await factory.ExecuteRedisCommandAsync("redis-cli", "KEYS", $"*{hotel.Id:D}*");
        redisKeys.ExitCode.ShouldBe(0L);
        redisKeys.Stdout.ShouldContain(hotel.Id.ToString("D"));

        // Bypass the API and mutate Postgres directly to prove GET /hotels/{id} is served from cache.
        using (IServiceScope scope = factory.Services.CreateScope())
        {
            AppDbContext dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            string directMutation = $"Bypassed-{Guid.NewGuid():N}";
            await dbContext.Database.ExecuteSqlInterpolatedAsync(
                $"""UPDATE hotels SET "Name" = {directMutation} WHERE "Id" = {hotel.Id}""");
        }

        HttpResponseMessage cachedGet = await _client.GetAsync($"/hotels/{hotel.Id}");
        cachedGet.StatusCode.ShouldBe(HttpStatusCode.OK);
        HotelResponse cachedDto = (await cachedGet.Content.ReadFromJsonAsync<HotelResponse>(JsonOptions))!;
        cachedDto.Name.ShouldBe(hotel.Name);

        // Update via PUT /hotels/{id} -> invalidates HybridCache (L1 + Redis L2).
        string updatedName = $"Invalidated-{Guid.NewGuid():N}";
        HttpResponseMessage updateResponse = await _client.PutAsJsonAsync($"/hotels/{hotel.Id}", new
        {
            name = updatedName,
            city = hotel.City,
            address = hotel.Address,
            stars = 5,
            description = "Cache invalidated via PUT"
        });
        updateResponse.StatusCode.ShouldBe(HttpStatusCode.OK);

        HttpResponseMessage afterUpdateGet = await _client.GetAsync($"/hotels/{hotel.Id}");
        afterUpdateGet.StatusCode.ShouldBe(HttpStatusCode.OK);
        HotelResponse refreshedDto = (await afterUpdateGet.Content.ReadFromJsonAsync<HotelResponse>(JsonOptions))!;
        refreshedDto.Name.ShouldBe(updatedName);
        refreshedDto.Stars.ShouldBe(5);
    }

    [Fact]
    public async Task MinimalApiEndpoints_ExposeOpenApiMetadata_AndExactStatusCodes()
    {
        HttpResponseMessage openApiResponse = await _client.GetAsync("/openapi/v1.json");
        openApiResponse.StatusCode.ShouldBe(HttpStatusCode.OK);

        using JsonDocument doc = JsonDocument.Parse(await openApiResponse.Content.ReadAsStringAsync());
        JsonElement paths = doc.RootElement.GetProperty("paths");
        paths.TryGetProperty("/hotels", out _).ShouldBeTrue();
        paths.TryGetProperty("/hotels/{id}", out _).ShouldBeTrue();
        paths.TryGetProperty("/hotels/search", out _).ShouldBeTrue();
        paths.TryGetProperty("/hotels/{id}/room-types", out _).ShouldBeTrue();
        paths.TryGetProperty("/hotels/{id}/room-types/{roomTypeId}/price", out _).ShouldBeTrue();
        paths.TryGetProperty("/bookings", out _).ShouldBeTrue();
        paths.TryGetProperty("/bookings/{id}", out _).ShouldBeTrue();
        paths.TryGetProperty("/bookings/{id}/cancel", out _).ShouldBeTrue();
        paths.TryGetProperty("/bookings/{id}/complete", out _).ShouldBeTrue();

        // 201 Created + Location header on POST /hotels
        HttpResponseMessage createHotel = await _client.PostAsJsonAsync("/hotels", new
        {
            name = $"Meta Hotel {Guid.NewGuid():N}",
            city = $"MetaCity-{Guid.NewGuid():N}",
            address = "1 Metadata Way",
            stars = 4,
            description = "OpenAPI status check"
        });
        createHotel.StatusCode.ShouldBe(HttpStatusCode.Created);
        HotelResponse hotel = (await createHotel.Content.ReadFromJsonAsync<HotelResponse>(JsonOptions))!;
        createHotel.Headers.Location.ShouldNotBeNull();
        createHotel.Headers.Location.OriginalString.ShouldBe($"/hotels/{hotel.Id}");

        // 200 OK on GET /hotels/{id}
        (await _client.GetAsync($"/hotels/{hotel.Id}")).StatusCode.ShouldBe(HttpStatusCode.OK);

        // 201 Created + Location header on POST /hotels/{id}/room-types and POST /bookings
        HttpResponseMessage createRoomType = await _client.PostAsJsonAsync($"/hotels/{hotel.Id}/room-types", new
        {
            name = "Standard",
            capacity = 2,
            pricePerNight = 110.00m,
            count = 1
        });
        createRoomType.StatusCode.ShouldBe(HttpStatusCode.Created);
        createRoomType.Headers.Location.ShouldNotBeNull();
        createRoomType.Headers.Location.OriginalString.ShouldBe($"/hotels/{hotel.Id}/room-types");
        RoomTypeResponse roomType = (await createRoomType.Content.ReadFromJsonAsync<RoomTypeResponse>(JsonOptions))!;

        DateOnly checkIn = NextDayOfWeek(DayOfWeek.Monday, minDaysAhead: 12);
        HttpResponseMessage createBooking = await PostBookingAsync(roomType.Id, checkIn, checkIn.AddDays(2), guests: 1);
        createBooking.StatusCode.ShouldBe(HttpStatusCode.Created);
        BookingResponse booking = (await createBooking.Content.ReadFromJsonAsync<BookingResponse>(JsonOptions))!;
        createBooking.Headers.Location.ShouldNotBeNull();
        createBooking.Headers.Location.OriginalString.ShouldBe($"/bookings/{booking.Id}");

        // 400 BadRequest, 404 NotFound, 409 Conflict, 204 NoContent
        HttpResponseMessage badRequest = await _client.PostAsJsonAsync("/hotels", new
        {
            name = "",
            city = "Cairo",
            address = "1 St",
            stars = 9
        });
        badRequest.StatusCode.ShouldBe(HttpStatusCode.BadRequest);

        (await _client.GetAsync($"/hotels/{Guid.NewGuid()}")).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await _client.DeleteAsync($"/hotels/{hotel.Id}")).StatusCode.ShouldBe(HttpStatusCode.Conflict);

        HotelResponse deletable = await CreateHotelAsync($"DelMeta-{Guid.NewGuid():N}");
        (await _client.DeleteAsync($"/hotels/{deletable.Id}")).StatusCode.ShouldBe(HttpStatusCode.NoContent);
    }

    private static DateOnly NextDayOfWeek(DayOfWeek targetDay, int minDaysAhead = 7)
    {
        DateOnly date = DateOnly.FromDateTime(DateTime.UtcNow).AddDays(minDaysAhead);
        int offset = ((int)targetDay - (int)date.DayOfWeek + 7) % 7;
        return date.AddDays(offset);
    }

    private Task<HttpResponseMessage> PostBookingAsync(
        Guid roomTypeId,
        DateOnly checkIn,
        DateOnly checkOut,
        int guests) =>
        _client.PostAsJsonAsync("/bookings", new
        {
            roomTypeId,
            guestName = "Integration Tester",
            guestEmail = "tester@example.com",
            checkIn,
            checkOut,
            guests
        });

    private async Task<HotelResponse> CreateHotelAsync(string city)
    {
        HttpResponseMessage response = await _client.PostAsJsonAsync("/hotels", new
        {
            name = $"Hotel {Guid.NewGuid():N}",
            city,
            address = "1 Integration Test Street",
            stars = 4,
            description = "Created by an integration test."
        });

        response.StatusCode.ShouldBe(HttpStatusCode.Created);
        return (await response.Content.ReadFromJsonAsync<HotelResponse>(JsonOptions))!;
    }

    private async Task<RoomTypeResponse> CreateRoomTypeAsync(
        Guid hotelId,
        decimal pricePerNight,
        int count,
        string name = "Double")
    {
        HttpResponseMessage response = await _client.PostAsJsonAsync($"/hotels/{hotelId}/room-types", new
        {
            name,
            capacity = 2,
            pricePerNight,
            count
        });

        response.StatusCode.ShouldBe(HttpStatusCode.Created);
        return (await response.Content.ReadFromJsonAsync<RoomTypeResponse>(JsonOptions))!;
    }

    private async Task<PagedResponse<HotelSearchItemResponse>> SearchAsync(
        string city,
        DateOnly checkIn,
        DateOnly checkOut,
        int guests)
    {
        string url =
            $"/hotels/search?city={Uri.EscapeDataString(city)}&checkIn={checkIn:yyyy-MM-dd}&checkOut={checkOut:yyyy-MM-dd}&guests={guests}&page=1&pageSize=10";

        HttpResponseMessage response = await _client.GetAsync(url);
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        return (await response.Content.ReadFromJsonAsync<PagedResponse<HotelSearchItemResponse>>(JsonOptions))!;
    }
}
