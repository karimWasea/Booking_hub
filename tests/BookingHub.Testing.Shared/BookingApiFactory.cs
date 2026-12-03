using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using BookingHub.BuildingBlocks.Infrastructure.Persistence;
using BookingHub.Modules.Catalog.Contracts.Dtos;
using BookingHub.Modules.Search.Contracts.Dtos;
using DotNet.Testcontainers.Containers;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;
using Testcontainers.PostgreSql;
using Testcontainers.Redis;
using Xunit;

namespace BookingHub.Testing.Shared;

/// <summary>
/// Shared Testcontainers fixture (PostgreSQL 17 + Redis 7) used by every module's
/// integration test suite and cross-module E2E tests. Runs all module schema migrations
/// automatically via registered <see cref="IModuleMigrationRunner"/> instances.
/// </summary>
public sealed class BookingApiFactory : WebApplicationFactory<Program>, IAsyncLifetime
{
    public static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() }
    };

    private readonly PostgreSqlContainer _postgres = new PostgreSqlBuilder("postgres:17-alpine")
        .WithDatabase("bookinghub_tests")
        .WithUsername("postgres")
        .WithPassword("postgres")
        .Build();

    private readonly RedisContainer _redis = new RedisBuilder("redis:7-alpine")
        .Build();

    public string PostgresConnectionString => _postgres.GetConnectionString();

    public async Task InitializeAsync()
    {
        await Task.WhenAll(_postgres.StartAsync(), _redis.StartAsync());

        using IServiceScope scope = Services.CreateScope();
        foreach (IModuleMigrationRunner runner in scope.ServiceProvider.GetServices<IModuleMigrationRunner>())
        {
            await runner.MigrateAsync();
        }
    }

    public Task<ExecResult> ExecuteRedisCommandAsync(params string[] command) =>
        _redis.ExecAsync(command);

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.UseSetting("ConnectionStrings:DefaultConnection", _postgres.GetConnectionString());
        builder.UseSetting("ConnectionStrings:Redis", _redis.GetConnectionString());
        builder.UseSetting("Booking:MaxNights", "30");
        builder.UseSetting("Booking:FreeCancellationHours", "48");
        builder.UseSetting("Booking:CancellationHours", "0");
        builder.UseSetting("Database:AutoMigrate", "false");
        builder.UseSetting("Database:Seed", "false");
        builder.UseSetting("OpenApi:Enabled", "true");
    }

    async Task IAsyncLifetime.DisposeAsync()
    {
        await base.DisposeAsync();
        await Task.WhenAll(
            _postgres.DisposeAsync().AsTask(),
            _redis.DisposeAsync().AsTask());
    }
}

public static class BookingTestHelpers
{
    public static DateOnly NextDayOfWeek(DayOfWeek targetDay, int minDaysAhead = 7)
    {
        DateOnly date = DateOnly.FromDateTime(DateTime.UtcNow).AddDays(minDaysAhead);
        int offset = ((int)targetDay - (int)date.DayOfWeek + 7) % 7;
        return date.AddDays(offset);
    }

    public static async Task<HotelResponse> CreateHotelAsync(
        HttpClient client,
        string city,
        string? name = null,
        int stars = 4)
    {
        HttpResponseMessage response = await client.PostAsJsonAsync("/hotels", new
        {
            name = name ?? $"Hotel {Guid.NewGuid():N}",
            city,
            address = "1 Integration Test Street",
            stars,
            description = "Created by an integration test."
        });

        response.StatusCode.ShouldBe(HttpStatusCode.Created);
        return (await response.Content.ReadFromJsonAsync<HotelResponse>(BookingApiFactory.JsonOptions))!;
    }

    public static async Task<RoomTypeResponse> CreateRoomTypeAsync(
        HttpClient client,
        Guid hotelId,
        decimal pricePerNight,
        int count,
        string name = "Double",
        int capacity = 2)
    {
        HttpResponseMessage response = await client.PostAsJsonAsync($"/hotels/{hotelId}/room-types", new
        {
            name,
            capacity,
            pricePerNight,
            count
        });

        response.StatusCode.ShouldBe(HttpStatusCode.Created);
        return (await response.Content.ReadFromJsonAsync<RoomTypeResponse>(BookingApiFactory.JsonOptions))!;
    }

    public static Task<HttpResponseMessage> PostBookingAsync(
        HttpClient client,
        Guid roomTypeId,
        DateOnly checkIn,
        DateOnly checkOut,
        int guests,
        string guestName = "Integration Tester",
        string guestEmail = "tester@example.com") =>
        client.PostAsJsonAsync("/bookings", new
        {
            roomTypeId,
            guestName,
            guestEmail,
            checkIn,
            checkOut,
            guests
        });

    public static async Task<PagedResponse<HotelSearchItemResponse>> SearchAsync(
        HttpClient client,
        string city,
        DateOnly checkIn,
        DateOnly checkOut,
        int guests,
        string routePrefix = "")
    {
        string url =
            $"{routePrefix}/hotels/search?city={Uri.EscapeDataString(city)}&checkIn={checkIn:yyyy-MM-dd}&checkOut={checkOut:yyyy-MM-dd}&guests={guests}&page=1&pageSize=10";

        HttpResponseMessage response = await client.GetAsync(url);
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        return (await response.Content.ReadFromJsonAsync<PagedResponse<HotelSearchItemResponse>>(BookingApiFactory.JsonOptions))!;
    }
}
