using System.Net.Http.Json;
using System.Text.Json;
using BookingHub.BuildingBlocks.Web.Endpoints;
using BookingHub.BuildingBlocks.Web.Security;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Options;

namespace BookingHub.Modules.Tenants.Api.Endpoints;

public sealed record LoginRequest(string Username, string Password);

public sealed record LoginResponse(string AccessToken, int ExpiresIn, string TokenType);

internal sealed class LoginEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPost("/auth/login", async (
                LoginRequest request,
                IHttpClientFactory httpClientFactory,
                IOptions<KeycloakOptions> keycloakOptions,
                CancellationToken cancellationToken) =>
            {
                if (string.IsNullOrWhiteSpace(request.Username) || string.IsNullOrWhiteSpace(request.Password))
                {
                    return Results.Problem(
                        title: "Invalid credentials",
                        detail: "Username and password are required.",
                        statusCode: StatusCodes.Status400BadRequest);
                }

                KeycloakOptions kc = keycloakOptions.Value;
                string tokenUrl = ResolveInternalTokenUrl(kc);

                using HttpClient httpClient = httpClientFactory.CreateClient();
                using FormUrlEncodedContent form = new(new Dictionary<string, string>
                {
                    ["grant_type"] = "password",
                    ["client_id"] = kc.ClientId,
                    ["username"] = request.Username.Trim(),
                    ["password"] = request.Password
                });

                using HttpResponseMessage response = await httpClient.PostAsync(tokenUrl, form, cancellationToken);
                if (!response.IsSuccessStatusCode)
                {
                    return Results.Problem(
                        title: "Authentication failed",
                        detail: "Invalid username or password.",
                        statusCode: StatusCodes.Status401Unauthorized);
                }

                JsonElement payload = await response.Content.ReadFromJsonAsync<JsonElement>(cancellationToken);
                string accessToken = payload.GetProperty("access_token").GetString() ?? string.Empty;
                int expiresIn = payload.TryGetProperty("expires_in", out JsonElement exp) ? exp.GetInt32() : 900;
                string tokenType = payload.TryGetProperty("token_type", out JsonElement tt)
                    ? tt.GetString() ?? "Bearer"
                    : "Bearer";

                return Results.Ok(new LoginResponse(accessToken, expiresIn, tokenType));
            })
            .WithTags("Auth")
            .WithSummary("Sign in with username and password (Keycloak)")
            .WithDescription("Exchanges credentials with Keycloak for a signed JWT access token used by the Angular SPA.")
            .AllowAnonymous()
            .WithMetadata(new PlatformScopeMetadata())
            .Produces<LoginResponse>()
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status401Unauthorized);
    }

    private static string ResolveInternalTokenUrl(KeycloakOptions kc)
    {
        if (!string.IsNullOrWhiteSpace(kc.MetadataAddress) &&
            kc.MetadataAddress.Contains("/.well-known/openid-configuration", StringComparison.OrdinalIgnoreCase))
        {
            return kc.MetadataAddress.Replace(
                "/.well-known/openid-configuration",
                "/protocol/openid-connect/token",
                StringComparison.OrdinalIgnoreCase);
        }

        return kc.GetTokenUrl();
    }
}
