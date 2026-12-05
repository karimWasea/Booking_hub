using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Serialization;
using BookingHub.BuildingBlocks.Infrastructure.Persistence;
using BookingHub.BuildingBlocks.Web.Security;
using BookingHub.Modules.Catalog.Contracts.Dtos;
using BookingHub.Modules.Search.Contracts.Dtos;
using BookingHub.Modules.Tenants.Application.Abstractions;
using DotNet.Testcontainers.Containers;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.Tokens;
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

    public const string TestIssuer = "http://localhost:8082/realms/bookinghub";
    public const string TestAudience = "bookinghub-api";
    public static readonly Guid DefaultTestTenantId = Guid.Parse("01950000-0000-7000-9000-000000000001");

    private readonly RSA _testRsa = RSA.Create(2048);
    private readonly RsaSecurityKey _testSigningKey;

    private readonly PostgreSqlContainer _postgres = new PostgreSqlBuilder("postgres:17-alpine")
        .WithDatabase("bookinghub_tests")
        .WithUsername("postgres")
        .WithPassword("postgres")
        .Build();

    private readonly RedisContainer _redis = new RedisBuilder("redis:7-alpine")
        .Build();

    public BookingApiFactory()
    {
        _testSigningKey = new RsaSecurityKey(_testRsa) { KeyId = "bookinghub-test-key" };
    }

    public string PostgresConnectionString => _postgres.GetConnectionString();

    /// <summary>
    /// Creates an <see cref="HttpClient"/> pre-authenticated with a signed JWT carrying
    /// <c>platform-admin</c> and <c>guest</c> roles so existing feature tests exercise the
    /// full JWT Bearer pipeline.
    /// </summary>
    public new HttpClient CreateClient() =>
        CreateClientForTenant(DefaultTestTenantId, BookingHubRoles.PlatformAdmin, BookingHubRoles.TenantAdmin, BookingHubRoles.Guest);

    /// <summary>
    /// Creates an <see cref="HttpClient"/> with no Authorization header to verify 401 behavior.
    /// </summary>
    public HttpClient CreateUnauthenticatedClient() => base.CreateClient();

    /// <summary>
    /// Creates an <see cref="HttpClient"/> authenticated with a real RSA-signed JWT containing
    /// the specified Keycloak <c>realm_access.roles</c> (without a <c>tenant_id</c> claim unless passed).
    /// </summary>
    public HttpClient CreateClientWithRoles(params string[] roles)
    {
        HttpClient client = base.CreateClient();
        string token = CreateJwtToken(roles);
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return client;
    }

    /// <summary>
    /// Creates an <see cref="HttpClient"/> authenticated for a specific tenant and roles.
    /// </summary>
    public HttpClient CreateClientForTenant(Guid tenantId, params string[] roles)
    {
        HttpClient client = base.CreateClient();
        string token = CreateJwtToken(roles, tenantId: tenantId.ToString());
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return client;
    }

    /// <summary>
    /// Mints a signed JWT mimicking Keycloak's token structure (<c>realm_access.roles</c>,
    /// <c>iss</c>, <c>aud</c>, <c>exp</c>) for authentication and authorization tests.
    /// </summary>
    public string CreateJwtToken(
        string[] roles,
        string? issuer = null,
        string? audience = null,
        DateTime? notBefore = null,
        DateTime? expires = null,
        string? tenantId = null,
        string username = "test-user")
    {
        DateTime now = DateTime.UtcNow;
        List<Claim> claims =
        [
            new(JwtRegisteredClaimNames.Sub, Guid.NewGuid().ToString()),
            new("preferred_username", username),
            new("realm_access", JsonSerializer.Serialize(new { roles }))
        ];

        if (!string.IsNullOrWhiteSpace(tenantId))
        {
            claims.Add(new Claim("tenant_id", tenantId));
        }

        SigningCredentials credentials = new(_testSigningKey, SecurityAlgorithms.RsaSha256);
        JwtSecurityToken token = new(
            issuer: issuer ?? TestIssuer,
            audience: audience ?? TestAudience,
            claims: claims,
            notBefore: notBefore ?? now.AddMinutes(-1),
            expires: expires ?? now.AddMinutes(15),
            signingCredentials: credentials);

        return new JwtSecurityTokenHandler().WriteToken(token);
    }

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
        builder.UseSetting("Keycloak:Authority", TestIssuer);
        builder.UseSetting("Keycloak:Audience", TestAudience);
        builder.UseSetting("Keycloak:ClientId", "bookinghub-web");
        builder.UseSetting("Keycloak:RequireHttpsMetadata", "false");
        builder.UseSetting("RateLimiting:Enabled", "false");

        builder.ConfigureTestServices(services =>
        {
            services.AddScoped<IKeycloakAdminClient, FakeKeycloakAdminClient>();
            services.PostConfigure<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme, options =>
            {
                options.Authority = null;
                options.MetadataAddress = string.Empty;
                options.Configuration = new Microsoft.IdentityModel.Protocols.OpenIdConnect.OpenIdConnectConfiguration
                {
                    Issuer = TestIssuer,
                    SigningKeys = { _testSigningKey }
                };
                options.TokenValidationParameters.IssuerSigningKey = _testSigningKey;
                options.TokenValidationParameters.ValidIssuers = [TestIssuer];
                options.TokenValidationParameters.ValidAudience = TestAudience;
            });
        });
    }

    async Task IAsyncLifetime.DisposeAsync()
    {
        await base.DisposeAsync();
        _testRsa.Dispose();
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
