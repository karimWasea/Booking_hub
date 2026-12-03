using System.Net;
using System.Net.Http.Json;
using BookingHub.Modules.Catalog.Contracts.Dtos;
using BookingHub.Modules.Catalog.Infrastructure.Data;
using BookingHub.Testing.Shared;
using DotNet.Testcontainers.Containers;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;

namespace Catalog.IntegrationTests;

public sealed class CatalogModuleIntegrationTests(BookingApiFactory factory)
    : IClassFixture<BookingApiFactory>
{
    private readonly HttpClient _client = factory.CreateClient();

    [Fact]
    public async Task CatalogDbContext_UsesIsolatedCatalogSchema_AndHasNoPendingModelChanges()
    {
        using IServiceScope scope = factory.Services.CreateScope();
        CatalogDbContext dbContext = scope.ServiceProvider.GetRequiredService<CatalogDbContext>();

        dbContext.Database.HasPendingModelChanges().ShouldBeFalse();

        string? schema = dbContext.Model.GetDefaultSchema();
        schema.ShouldBe("catalog");
    }

    [Fact]
    public async Task HotelsAndRoomTypes_Crud_DuplicateGuard_AndPriceChange()
    {
        string city = $"CatalogCity-{Guid.NewGuid():N}";
        HotelResponse hotel = await BookingTestHelpers.CreateHotelAsync(_client, city);
        RoomTypeResponse roomType = await BookingTestHelpers.CreateRoomTypeAsync(
            _client, hotel.Id, pricePerNight: 150.00m, count: 3, name: "Deluxe Double");

        // Duplicate room type (case-insensitive) -> 409 Conflict
        HttpResponseMessage duplicate = await _client.PostAsJsonAsync($"/hotels/{hotel.Id}/room-types", new
        {
            name = "deluxe double",
            capacity = 2,
            pricePerNight = 160.00m,
            count = 1
        });
        duplicate.StatusCode.ShouldBe(HttpStatusCode.Conflict);

        // Change room type price -> 200 OK
        HttpResponseMessage patchResponse = await _client.PatchAsJsonAsync(
            $"/hotels/{hotel.Id}/room-types/{roomType.Id}/price",
            new { pricePerNight = 225.50m });
        patchResponse.StatusCode.ShouldBe(HttpStatusCode.OK);
        RoomTypeResponse updatedRt = (await patchResponse.Content.ReadFromJsonAsync<RoomTypeResponse>(BookingApiFactory.JsonOptions))!;
        updatedRt.PricePerNight.ShouldBe(225.50m);

        // Update hotel -> 200 OK
        HttpResponseMessage updateResponse = await _client.PutAsJsonAsync($"/hotels/{hotel.Id}", new
        {
            name = "Updated Palace",
            city,
            address = "99 New Corniche",
            stars = 5,
            description = "Renovated"
        });
        updateResponse.StatusCode.ShouldBe(HttpStatusCode.OK);
        HotelResponse updated = (await updateResponse.Content.ReadFromJsonAsync<HotelResponse>(BookingApiFactory.JsonOptions))!;
        updated.Name.ShouldBe("Updated Palace");
        updated.Stars.ShouldBe(5);

        // Invalid stars -> 400 ValidationProblemDetails
        HttpResponseMessage badStars = await _client.PostAsJsonAsync("/hotels", new
        {
            name = "Invalid Stars",
            city = "Cairo",
            address = "1 St",
            stars = 6
        });
        badStars.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        ValidationProblemDetails? validationProblem =
            await badStars.Content.ReadFromJsonAsync<ValidationProblemDetails>(BookingApiFactory.JsonOptions);
        validationProblem.ShouldNotBeNull();
        validationProblem.Errors.ShouldContainKey("Stars");
    }

    [Fact]
    public async Task DeleteHotel_ReturnsNoContentWhenUnused_AndConflictWhenBookingsExist()
    {
        HotelResponse unusedHotel = await BookingTestHelpers.CreateHotelAsync(_client, $"Unused-{Guid.NewGuid():N}");
        await BookingTestHelpers.CreateRoomTypeAsync(_client, unusedHotel.Id, 90m, 2);

        (await _client.DeleteAsync($"/hotels/{unusedHotel.Id}")).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await _client.GetAsync($"/hotels/{unusedHotel.Id}")).StatusCode.ShouldBe(HttpStatusCode.NotFound);

        HotelResponse bookedHotel = await BookingTestHelpers.CreateHotelAsync(_client, $"Booked-{Guid.NewGuid():N}");
        RoomTypeResponse roomType = await BookingTestHelpers.CreateRoomTypeAsync(_client, bookedHotel.Id, 110m, 1);
        DateOnly checkIn = BookingTestHelpers.NextDayOfWeek(DayOfWeek.Monday, minDaysAhead: 14);
        (await BookingTestHelpers.PostBookingAsync(_client, roomType.Id, checkIn, checkIn.AddDays(2), 1))
            .StatusCode.ShouldBe(HttpStatusCode.Created);

        (await _client.DeleteAsync($"/hotels/{bookedHotel.Id}")).StatusCode.ShouldBe(HttpStatusCode.Conflict);
    }

    [Fact]
    public async Task GetHotelById_CachesInRedis_AndInvalidatesOnUpdate()
    {
        string city = $"CacheCity-{Guid.NewGuid():N}";
        HotelResponse hotel = await BookingTestHelpers.CreateHotelAsync(_client, city);

        HttpResponseMessage initialGet = await _client.GetAsync($"/hotels/{hotel.Id}");
        initialGet.StatusCode.ShouldBe(HttpStatusCode.OK);

        ExecResult redisKeys = await factory.ExecuteRedisCommandAsync("redis-cli", "KEYS", $"*{hotel.Id:D}*");
        redisKeys.ExitCode.ShouldBe(0L);
        redisKeys.Stdout.ShouldContain(hotel.Id.ToString("D"));

        // Bypass API and update catalog.hotels directly to prove GET serves cached payload.
        using (IServiceScope scope = factory.Services.CreateScope())
        {
            CatalogDbContext dbContext = scope.ServiceProvider.GetRequiredService<CatalogDbContext>();
            string directMutation = $"Bypassed-{Guid.NewGuid():N}";
            await dbContext.Database.ExecuteSqlInterpolatedAsync(
                $"""UPDATE catalog.hotels SET "Name" = {directMutation} WHERE "Id" = {hotel.Id}""");
        }

        HotelResponse cachedDto = (await _client.GetFromJsonAsync<HotelResponse>(
            $"/hotels/{hotel.Id}", BookingApiFactory.JsonOptions))!;
        cachedDto.Name.ShouldBe(hotel.Name);

        // Update via PUT -> invalidates cache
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

        HotelResponse refreshedDto = (await _client.GetFromJsonAsync<HotelResponse>(
            $"/hotels/{hotel.Id}", BookingApiFactory.JsonOptions))!;
        refreshedDto.Name.ShouldBe(updatedName);
    }
}
