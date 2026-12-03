using System.Net;
using System.Net.Http.Json;
using BookingHub.Modules.Booking.Contracts.Dtos;
using BookingHub.Modules.Booking.Infrastructure.Data;
using BookingHub.Modules.Catalog.Contracts.Dtos;
using BookingHub.Modules.Search.Contracts.Dtos;
using BookingHub.Testing.Shared;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;

namespace Booking.IntegrationTests;

public sealed class BookingModuleIntegrationTests(BookingApiFactory factory)
    : IClassFixture<BookingApiFactory>
{
    private readonly HttpClient _client = factory.CreateClient();

    [Fact]
    public void BookingDbContext_UsesIsolatedBookingSchema_AndHasNoPendingModelChanges()
    {
        using IServiceScope scope = factory.Services.CreateScope();
        BookingDbContext dbContext = scope.ServiceProvider.GetRequiredService<BookingDbContext>();

        dbContext.Database.HasPendingModelChanges().ShouldBeFalse();
        dbContext.Model.GetDefaultSchema().ShouldBe("booking");
    }

    [Fact]
    public async Task CreateBooking_TwentyParallelRequestsForLastRoom_ExactlyOneSucceeds()
    {
        string city = $"Concurrent-{Guid.NewGuid():N}";
        HotelResponse hotel = await BookingTestHelpers.CreateHotelAsync(_client, city);
        RoomTypeResponse roomType = await BookingTestHelpers.CreateRoomTypeAsync(_client, hotel.Id, 200m, count: 1);

        DateOnly checkIn = BookingTestHelpers.NextDayOfWeek(DayOfWeek.Monday, minDaysAhead: 14);
        DateOnly checkOut = checkIn.AddDays(2);

        Task<HttpResponseMessage>[] tasks = Enumerable.Range(0, 20)
            .Select(_ => BookingTestHelpers.PostBookingAsync(_client, roomType.Id, checkIn, checkOut, guests: 2))
            .ToArray();

        HttpResponseMessage[] responses = await Task.WhenAll(tasks);

        responses.Count(r => r.StatusCode == HttpStatusCode.Created).ShouldBe(1);
        responses.Count(r => r.StatusCode == HttpStatusCode.Conflict).ShouldBe(19);

        PagedResponse<HotelSearchItemResponse> searchAfter =
            await BookingTestHelpers.SearchAsync(_client, city, checkIn, checkOut, guests: 2);
        searchAfter.Items.ShouldNotContain(item => item.Id == hotel.Id);
    }

    [Fact]
    public async Task WeekendPricing_CancellationFee_DoubleCancel_AndCompleteLifecycle()
    {
        string city = $"Lifecycle-{Guid.NewGuid():N}";
        HotelResponse hotel = await BookingTestHelpers.CreateHotelAsync(_client, city);
        RoomTypeResponse roomType = await BookingTestHelpers.CreateRoomTypeAsync(_client, hotel.Id, 100m, count: 2);

        // Weekend stay: Fri 120 + Sat 120 + Sun 100 = 340
        DateOnly friCheckIn = BookingTestHelpers.NextDayOfWeek(DayOfWeek.Friday, minDaysAhead: 10);
        DateOnly monCheckOut = friCheckIn.AddDays(3);

        HttpResponseMessage createResp = await BookingTestHelpers.PostBookingAsync(_client, roomType.Id, friCheckIn, monCheckOut, 2);
        createResp.StatusCode.ShouldBe(HttpStatusCode.Created);
        BookingResponse booking = (await createResp.Content.ReadFromJsonAsync<BookingResponse>(BookingApiFactory.JsonOptions))!;
        booking.TotalPrice.ShouldBe(340m);
        booking.Status.ShouldBe(BookingStatusDto.Confirmed);
        booking.HotelName.ShouldBe(hotel.Name);

        // Free cancel (> 48h out)
        HttpResponseMessage cancel1 = await _client.PostAsync($"/bookings/{booking.Id}/cancel", null);
        cancel1.StatusCode.ShouldBe(HttpStatusCode.OK);
        BookingResponse cancelled = (await cancel1.Content.ReadFromJsonAsync<BookingResponse>(BookingApiFactory.JsonOptions))!;
        cancelled.Status.ShouldBe(BookingStatusDto.Cancelled);
        cancelled.CancellationFee.ShouldBe(0m);

        // Double cancel -> 409 Conflict
        HttpResponseMessage cancel2 = await _client.PostAsync($"/bookings/{booking.Id}/cancel", null);
        cancel2.StatusCode.ShouldBe(HttpStatusCode.Conflict);

        // Near check-in (tomorrow -> inside 48h) -> 1-night fee (100m)
        DateOnly nearCheckIn = DateOnly.FromDateTime(DateTime.UtcNow).AddDays(1);
        HttpResponseMessage nearResp = await BookingTestHelpers.PostBookingAsync(_client, roomType.Id, nearCheckIn, nearCheckIn.AddDays(2), 1);
        nearResp.StatusCode.ShouldBe(HttpStatusCode.Created);
        BookingResponse nearBooking = (await nearResp.Content.ReadFromJsonAsync<BookingResponse>(BookingApiFactory.JsonOptions))!;

        HttpResponseMessage lateCancel = await _client.PostAsync($"/bookings/{nearBooking.Id}/cancel", null);
        lateCancel.StatusCode.ShouldBe(HttpStatusCode.OK);
        BookingResponse lateCancelled = (await lateCancel.Content.ReadFromJsonAsync<BookingResponse>(BookingApiFactory.JsonOptions))!;
        lateCancelled.CancellationFee.ShouldBe(100m);

        // Complete booking -> rejects subsequent cancel
        HttpResponseMessage bookToComplete = await BookingTestHelpers.PostBookingAsync(_client, roomType.Id, friCheckIn, monCheckOut, 1);
        BookingResponse toComplete = (await bookToComplete.Content.ReadFromJsonAsync<BookingResponse>(BookingApiFactory.JsonOptions))!;
        HttpResponseMessage completedResp = await _client.PostAsync($"/bookings/{toComplete.Id}/complete", null);
        completedResp.StatusCode.ShouldBe(HttpStatusCode.OK);
        BookingResponse completed = (await completedResp.Content.ReadFromJsonAsync<BookingResponse>(BookingApiFactory.JsonOptions))!;
        completed.Status.ShouldBe(BookingStatusDto.Completed);

        HttpResponseMessage cancelCompleted = await _client.PostAsync($"/bookings/{toComplete.Id}/cancel", null);
        cancelCompleted.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        ProblemDetails? problem = await cancelCompleted.Content.ReadFromJsonAsync<ProblemDetails>(BookingApiFactory.JsonOptions);
        problem.ShouldNotBeNull();
        problem.Extensions.ShouldContainKey("errorCode");
    }

    [Fact]
    public async Task CreateBooking_ValidatesUnknownRoomTypeAndMaxNights()
    {
        DateOnly checkIn = BookingTestHelpers.NextDayOfWeek(DayOfWeek.Monday, minDaysAhead: 10);

        (await BookingTestHelpers.PostBookingAsync(_client, Guid.NewGuid(), checkIn, checkIn.AddDays(2), 1))
            .StatusCode.ShouldBe(HttpStatusCode.NotFound);

        HotelResponse hotel = await BookingTestHelpers.CreateHotelAsync(_client, $"LongStay-{Guid.NewGuid():N}");
        RoomTypeResponse roomType = await BookingTestHelpers.CreateRoomTypeAsync(_client, hotel.Id, 100m, 1);

        HttpResponseMessage tooLong = await BookingTestHelpers.PostBookingAsync(_client, roomType.Id, checkIn, checkIn.AddDays(31), 1);
        tooLong.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }
}
