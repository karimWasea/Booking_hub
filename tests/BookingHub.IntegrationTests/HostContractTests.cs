using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using BookingHub.Modules.Catalog.Contracts.Dtos;
using BookingHub.Testing.Shared;
using Npgsql;
using Shouldly;

namespace BookingHub.IntegrationTests;

public sealed class HostContractTests(BookingApiFactory factory) : IClassFixture<BookingApiFactory>
{
    private readonly HttpClient _client = factory.CreateClient();

    [Fact]
    public async Task HealthEndpoints_AreHealthy()
    {
        (await _client.GetAsync("/health/live")).StatusCode.ShouldBe(HttpStatusCode.OK);
        (await _client.GetAsync("/health/ready")).StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Database_HasFourIsolatedModuleSchemas_WithDedicatedMigrationHistoryTables()
    {
        await using NpgsqlConnection conn = new(factory.PostgresConnectionString);
        await conn.OpenAsync();

        string[] expectedSchemas = ["catalog", "booking", "search", "notifications"];
        foreach (string schema in expectedSchemas)
        {
            await using NpgsqlCommand cmd = new(
                """
                SELECT COUNT(*)
                FROM information_schema.tables
                WHERE table_schema = @schema
                  AND table_name = '__EFMigrationsHistory'
                """,
                conn);
            cmd.Parameters.AddWithValue("schema", schema);

            long count = (long)(await cmd.ExecuteScalarAsync())!;
            count.ShouldBe(1L, $"Expected dedicated '__EFMigrationsHistory' table in schema '{schema}'.");
        }
    }

    [Fact]
    public async Task ApiPrefixRewrite_AndOpenApiEndpoints_WorkAcrossAllModules()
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
        HotelResponse hotel = (await createHotelResponse.Content.ReadFromJsonAsync<HotelResponse>(BookingApiFactory.JsonOptions))!;

        (await _client.GetAsync($"/hotels/{hotel.Id}")).StatusCode.ShouldBe(HttpStatusCode.OK);
        (await _client.GetAsync($"/api/hotels/{hotel.Id}")).StatusCode.ShouldBe(HttpStatusCode.OK);
    }
}
