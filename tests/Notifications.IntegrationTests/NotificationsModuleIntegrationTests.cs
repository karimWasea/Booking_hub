using System.Net;
using System.Net.Http.Json;
using BookingHub.Modules.Booking.Contracts.Dtos;
using BookingHub.Modules.Catalog.Contracts.Dtos;
using BookingHub.Modules.Notifications.Contracts;
using BookingHub.Modules.Notifications.Infrastructure.Data;
using BookingHub.Testing.Shared;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;

namespace Notifications.IntegrationTests;

public sealed class NotificationsModuleIntegrationTests(BookingApiFactory factory)
    : IClassFixture<BookingApiFactory>
{
    private readonly HttpClient _client = factory.CreateClient();

    [Fact]
    public void NotificationsDbContext_UsesIsolatedNotificationsSchema_AndHasNoPendingModelChanges()
    {
        using IServiceScope scope = factory.Services.CreateScope();
        NotificationsDbContext dbContext = scope.ServiceProvider.GetRequiredService<NotificationsDbContext>();

        dbContext.Database.HasPendingModelChanges().ShouldBeFalse();
        dbContext.Model.GetDefaultSchema().ShouldBe("notifications");
    }

    [Fact]
    public async Task BookingLifecycleEvents_RecordDeliveriesInNotificationsSchema()
    {
        string city = $"NotifCity-{Guid.NewGuid():N}";
        HotelResponse hotel = await BookingTestHelpers.CreateHotelAsync(_client, city);
        RoomTypeResponse roomType = await BookingTestHelpers.CreateRoomTypeAsync(_client, hotel.Id, 130m, count: 2);

        DateOnly checkIn = BookingTestHelpers.NextDayOfWeek(DayOfWeek.Monday, minDaysAhead: 12);
        DateOnly checkOut = checkIn.AddDays(2);

        HttpResponseMessage bookResp = await BookingTestHelpers.PostBookingAsync(
            _client, roomType.Id, checkIn, checkOut, 1, "Nadia Guest", "nadia@example.com");
        bookResp.StatusCode.ShouldBe(HttpStatusCode.Created);
        BookingResponse booking = (await bookResp.Content.ReadFromJsonAsync<BookingResponse>(BookingApiFactory.JsonOptions))!;

        (await _client.PostAsync($"/bookings/{booking.Id}/cancel", null)).StatusCode.ShouldBe(HttpStatusCode.OK);

        using IServiceScope scope = factory.Services.CreateScope();
        INotificationsApi notificationsApi = scope.ServiceProvider.GetRequiredService<INotificationsApi>();
        IReadOnlyList<NotificationDeliveryDto> deliveries =
            await notificationsApi.GetDeliveriesForBookingAsync(booking.Id);

        deliveries.Count.ShouldBe(2);
        deliveries.Select(d => d.NotificationType).ShouldBe(["BookingConfirmation", "BookingCancellation"]);
        deliveries.All(d => d.RecipientEmail == "nadia@example.com" && d.Status == "Sent").ShouldBeTrue();
    }
}
