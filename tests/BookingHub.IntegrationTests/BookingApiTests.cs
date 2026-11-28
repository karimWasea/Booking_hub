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

        PagedResult<SearchItem> search = await SearchAsync(city, checkIn, checkOut, guests: 2);
        SearchItem item = search.Items.Single(item => item.Id == hotel.Id);
        RoomTypeItem foundRoomType = item.RoomTypes.Single(rt => rt.Id == roomType.Id);
        foundRoomType.AvailableCount.ShouldBe(2);
        foundRoomType.TotalPrice.ShouldBe(450.00m);

        var createBooking = new
        {
            roomTypeId = roomType.Id,
            guestName = "Integration Tester",
            guestEmail = "tester@example.com",
            checkIn,
            checkOut,
            guests = 2
        };

        HttpResponseMessage bookingResponse = await _client.PostAsJsonAsync("/bookings", createBooking);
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

        HttpResponseMessage response = await _client.PostAsJsonAsync("/bookings", new
        {
            roomTypeId = Guid.NewGuid(),
            guestName = "No Room",
            guestEmail = "noroom@example.com",
            checkIn,
            checkOut,
            guests = 1
        });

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

        HttpResponseMessage response = await _client.PostAsJsonAsync("/bookings", new
        {
            roomTypeId = roomType.Id,
            guestName = "Long Stay",
            guestEmail = "longstay@example.com",
            checkIn,
            checkOut,
            guests = 1
        });

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);

        ValidationProblemDetails? problem =
            await response.Content.ReadFromJsonAsync<ValidationProblemDetails>(JsonOptions);
        problem.ShouldNotBeNull();
        problem.Errors.ShouldContainKey("CheckOut");
    }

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
        int count)
    {
        HttpResponseMessage response = await _client.PostAsJsonAsync($"/hotels/{hotelId}/room-types", new
        {
            name = "Double",
            capacity = 2,
            pricePerNight,
            count
        });

        response.StatusCode.ShouldBe(HttpStatusCode.Created);
        return (await response.Content.ReadFromJsonAsync<RoomTypeResponse>(JsonOptions))!;
    }

    private async Task<PagedResult<SearchItem>> SearchAsync(
        string city,
        DateOnly checkIn,
        DateOnly checkOut,
        int guests)
    {
        string url =
            $"/hotels/search?city={Uri.EscapeDataString(city)}&checkIn={checkIn:yyyy-MM-dd}&checkOut={checkOut:yyyy-MM-dd}&guests={guests}&page=1&pageSize=10";

        HttpResponseMessage response = await _client.GetAsync(url);
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        return (await response.Content.ReadFromJsonAsync<PagedResult<SearchItem>>(JsonOptions))!;
    }

    public sealed record PagedResult<T>(
        List<T> Items,
        int Page,
        int PageSize,
        int TotalCount,
        int TotalPages);

    public sealed record SearchItem(
        Guid Id,
        string Name,
        string City,
        List<RoomTypeItem> RoomTypes);

    public sealed record RoomTypeItem(
        Guid Id,
        string Name,
        int Capacity,
        decimal PricePerNight,
        int AvailableCount,
        decimal? TotalPrice);
}
