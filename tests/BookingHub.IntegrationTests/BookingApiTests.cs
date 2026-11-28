using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using BookingHub.Application.Dtos;
using BookingHub.Domain.Entities;
using Microsoft.AspNetCore.Mvc;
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
    public async Task FullFlow_CreateHotel_Search_Book_Cancel()
    {
        string city = $"Testville-{Guid.NewGuid():N}";
        HotelResponse hotel = await CreateHotelAsync(city);
        RoomTypeResponse roomType = await CreateRoomTypeAsync(hotel.Id, pricePerNight: 150.00m, count: 2);

        DateOnly checkIn = DateOnly.FromDateTime(DateTime.UtcNow).AddDays(10);
        DateOnly checkOut = checkIn.AddDays(3);

        PagedResponse<HotelSearchItemResponse> search = await SearchAsync(city, checkIn, checkOut, guests: 2);
        HotelSearchItemResponse item = search.Items.Single(item => item.Id == hotel.Id);
        AvailableRoomTypeResponse foundRoomType = item.RoomTypes.Single(rt => rt.Id == roomType.Id);
        foundRoomType.AvailableCount.ShouldBe(2);
        foundRoomType.TotalPrice.ShouldBe(450.00m);

        HttpResponseMessage bookingResponse = await PostBookingAsync(roomType.Id, checkIn, checkOut, guests: 2);
        bookingResponse.StatusCode.ShouldBe(HttpStatusCode.Created);

        BookingResponse booking =
            (await bookingResponse.Content.ReadFromJsonAsync<BookingResponse>(JsonOptions))!;
        booking.TotalPrice.ShouldBe(450.00m);
        booking.Nights.ShouldBe(3);
        booking.Status.ShouldBe(BookingStatus.Confirmed);

        HttpResponseMessage getResponse = await _client.GetAsync($"/bookings/{booking.Id}");
        getResponse.StatusCode.ShouldBe(HttpStatusCode.OK);

        HttpResponseMessage cancelResponse = await _client.PostAsync($"/bookings/{booking.Id}/cancel", null);
        cancelResponse.StatusCode.ShouldBe(HttpStatusCode.OK);

        BookingResponse cancelled =
            (await cancelResponse.Content.ReadFromJsonAsync<BookingResponse>(JsonOptions))!;
        cancelled.Status.ShouldBe(BookingStatus.Cancelled);
        cancelled.CancelledAtUtc.ShouldNotBeNull();
    }

    [Fact]
    public async Task CreateBooking_ConcurrentRequestsForLastRoom_PreventsOverbooking()
    {
        string city = $"Concurrent-{Guid.NewGuid():N}";
        HotelResponse hotel = await CreateHotelAsync(city);
        RoomTypeResponse roomType = await CreateRoomTypeAsync(hotel.Id, pricePerNight: 200.00m, count: 1);

        DateOnly checkIn = DateOnly.FromDateTime(DateTime.UtcNow).AddDays(15);
        DateOnly checkOut = checkIn.AddDays(2);

        Task<HttpResponseMessage>[] tasks = Enumerable.Range(0, 4)
            .Select(_ => PostBookingAsync(roomType.Id, checkIn, checkOut, guests: 2))
            .ToArray();

        HttpResponseMessage[] responses = await Task.WhenAll(tasks);

        responses.Count(r => r.StatusCode == HttpStatusCode.Created).ShouldBe(1);
        responses.Count(r => r.StatusCode == HttpStatusCode.Conflict).ShouldBe(3);
    }

    [Fact]
    public async Task CancelBooking_Twice_ReturnsConflict()
    {
        string city = $"DoubleCancel-{Guid.NewGuid():N}";
        HotelResponse hotel = await CreateHotelAsync(city);
        RoomTypeResponse roomType = await CreateRoomTypeAsync(hotel.Id, pricePerNight: 120.00m, count: 1);

        DateOnly checkIn = DateOnly.FromDateTime(DateTime.UtcNow).AddDays(12);
        DateOnly checkOut = checkIn.AddDays(2);

        HttpResponseMessage createdResponse = await PostBookingAsync(roomType.Id, checkIn, checkOut, guests: 1);
        createdResponse.StatusCode.ShouldBe(HttpStatusCode.Created);
        BookingResponse booking =
            (await createdResponse.Content.ReadFromJsonAsync<BookingResponse>(JsonOptions))!;

        HttpResponseMessage firstCancel = await _client.PostAsync($"/bookings/{booking.Id}/cancel", null);
        firstCancel.StatusCode.ShouldBe(HttpStatusCode.OK);

        HttpResponseMessage secondCancel = await _client.PostAsync($"/bookings/{booking.Id}/cancel", null);
        secondCancel.StatusCode.ShouldBe(HttpStatusCode.Conflict);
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
        DateOnly checkIn = DateOnly.FromDateTime(DateTime.UtcNow).AddDays(14);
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
        DateOnly checkIn = DateOnly.FromDateTime(DateTime.UtcNow).AddDays(10);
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

        DateOnly checkIn = DateOnly.FromDateTime(DateTime.UtcNow).AddDays(10);
        DateOnly checkOut = checkIn.AddDays(31);

        HttpResponseMessage response = await PostBookingAsync(roomType.Id, checkIn, checkOut, guests: 1);

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);

        ValidationProblemDetails? problem =
            await response.Content.ReadFromJsonAsync<ValidationProblemDetails>(JsonOptions);
        problem.ShouldNotBeNull();
        problem.Errors.ShouldContainKey("CheckOut");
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
