using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using BookingHub.BuildingBlocks.Web.Security;
using BookingHub.Testing.Shared;
using Shouldly;

namespace BookingHub.IntegrationTests;

public sealed class AuthenticationIntegrationTests(BookingApiFactory factory) : IClassFixture<BookingApiFactory>
{
    [Fact]
    public async Task ProtectedEndpoint_WithoutToken_Returns401ProblemDetails()
    {
        using HttpClient client = factory.CreateUnauthenticatedClient();

        HttpResponseMessage response = await client.PostAsJsonAsync("/hotels", new
        {
            name = "Unauthorized Hotel",
            city = "Cairo",
            address = "1 No Token St",
            stars = 4,
            description = "Should be rejected"
        });

        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        response.Content.Headers.ContentType?.MediaType.ShouldBe("application/problem+json");
    }

    [Fact]
    public async Task BookingEndpoint_WithoutToken_Returns401ProblemDetails()
    {
        using HttpClient client = factory.CreateUnauthenticatedClient();

        HttpResponseMessage response = await client.GetAsync($"/bookings/{Guid.NewGuid()}");

        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        response.Content.Headers.ContentType?.MediaType.ShouldBe("application/problem+json");
    }

    [Fact]
    public async Task CatalogWriteEndpoint_WithGuestRole_Returns403ProblemDetails()
    {
        using HttpClient guestClient = factory.CreateClientWithRoles(BookingHubRoles.Guest);

        HttpResponseMessage response = await guestClient.PostAsJsonAsync("/hotels", new
        {
            name = "Forbidden Hotel",
            city = "Cairo",
            address = "1 Guest St",
            stars = 4,
            description = "Guests cannot create hotels"
        });

        response.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        response.Content.Headers.ContentType?.MediaType.ShouldBe("application/problem+json");
    }

    [Fact]
    public async Task CatalogWriteEndpoint_WithPlatformAdminRole_Returns201Created()
    {
        using HttpClient adminClient = factory.CreateClientWithRoles(BookingHubRoles.PlatformAdmin);

        HttpResponseMessage response = await adminClient.PostAsJsonAsync("/hotels", new
        {
            name = $"Admin Auth Hotel {Guid.NewGuid():N}",
            city = "Cairo",
            address = "100 Admin Ave",
            stars = 5,
            description = "Created by platform-admin"
        });

        response.StatusCode.ShouldBe(HttpStatusCode.Created);
    }

    [Fact]
    public async Task ProtectedEndpoint_WithExpiredToken_Returns401()
    {
        using HttpClient client = factory.CreateUnauthenticatedClient();
        string expiredToken = factory.CreateJwtToken(
            [BookingHubRoles.PlatformAdmin],
            notBefore: DateTime.UtcNow.AddMinutes(-20),
            expires: DateTime.UtcNow.AddMinutes(-5));
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", expiredToken);

        HttpResponseMessage response = await client.PostAsJsonAsync("/hotels", new
        {
            name = "Expired Token Hotel",
            city = "Cairo",
            address = "1 Expired St",
            stars = 4,
            description = "Should fail lifetime check"
        });

        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task ProtectedEndpoint_WithWrongIssuer_Returns401()
    {
        using HttpClient client = factory.CreateUnauthenticatedClient();
        string wrongIssuerToken = factory.CreateJwtToken(
            [BookingHubRoles.PlatformAdmin],
            issuer: "http://evil-idp.local/realms/fake");
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", wrongIssuerToken);

        HttpResponseMessage response = await client.PostAsJsonAsync("/hotels", new
        {
            name = "Wrong Issuer Hotel",
            city = "Cairo",
            address = "1 Evil St",
            stars = 4,
            description = "Should fail issuer check"
        });

        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task ProtectedEndpoint_WithWrongAudience_Returns401()
    {
        using HttpClient client = factory.CreateUnauthenticatedClient();
        string wrongAudienceToken = factory.CreateJwtToken(
            [BookingHubRoles.PlatformAdmin],
            audience: "some-other-api");
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", wrongAudienceToken);

        HttpResponseMessage response = await client.PostAsJsonAsync("/hotels", new
        {
            name = "Wrong Audience Hotel",
            city = "Cairo",
            address = "1 Wrong Aud St",
            stars = 4,
            description = "Should fail audience check"
        });

        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task OpenApiDocument_ExposesKeycloakOAuth2SecurityScheme()
    {
        using HttpClient client = factory.CreateUnauthenticatedClient();

        HttpResponseMessage response = await client.GetAsync("/openapi/v1.json");
        response.StatusCode.ShouldBe(HttpStatusCode.OK);

        string openApiJson = await response.Content.ReadAsStringAsync();
        openApiJson.ShouldContain("\"OAuth2\"");
        openApiJson.ShouldContain("protocol/openid-connect/auth");
        openApiJson.ShouldContain("protocol/openid-connect/token");
    }
}
