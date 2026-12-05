using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using BookingHub.Modules.Tenants.Application.Abstractions;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace BookingHub.Modules.Tenants.Infrastructure.Keycloak;

/// <summary>
/// Talks to the Keycloak Admin REST API using the <c>bookinghub-api</c> service-account
/// client credentials to create users, stamp their <c>tenant_id</c> attribute, assign their
/// realm role, and trigger an invite / password-setup email (T55).
/// </summary>
public sealed class KeycloakAdminClient(
    HttpClient httpClient,
    IConfiguration configuration,
    ILogger<KeycloakAdminClient> logger) : IKeycloakAdminClient
{
    public async Task<string> CreateAndInviteUserAsync(
        Guid tenantId,
        string email,
        string firstName,
        string lastName,
        string role,
        CancellationToken cancellationToken = default)
    {
        string baseUrl = ResolveKeycloakBaseUrl();
        string realm = configuration["Keycloak:Realm"] ?? "bookinghub";
        string clientId = configuration["Keycloak:AdminClientId"] ?? "bookinghub-api";
        string clientSecret = configuration["Keycloak:AdminClientSecret"] ?? "bookinghub-api-dev-secret";

        string adminToken = await GetServiceAccountTokenAsync(
            baseUrl,
            realm,
            clientId,
            clientSecret,
            cancellationToken);

        httpClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", adminToken);

        // 1. Create the user with tenant_id attribute.
        string createUserUrl = $"{baseUrl}/admin/realms/{realm}/users";
        object userPayload = new
        {
            username = email,
            email,
            firstName,
            lastName,
            enabled = true,
            emailVerified = false,
            requiredActions = new[] { "UPDATE_PASSWORD" },
            attributes = new Dictionary<string, string[]>
            {
                ["tenant_id"] = [tenantId.ToString()]
            }
        };

        using HttpResponseMessage createResponse = await httpClient.PostAsJsonAsync(
            createUserUrl,
            userPayload,
            cancellationToken);

        createResponse.EnsureSuccessStatusCode();

        string? location = createResponse.Headers.Location?.ToString();
        string userId = location?.Split('/', StringSplitOptions.RemoveEmptyEntries).LastOrDefault()
            ?? Guid.CreateVersion7().ToString();

        // 2. Assign the requested realm role.
        string roleUrl = $"{baseUrl}/admin/realms/{realm}/roles/{Uri.EscapeDataString(role)}";
        using HttpResponseMessage roleResp = await httpClient.GetAsync(roleUrl, cancellationToken);
        if (roleResp.IsSuccessStatusCode)
        {
            JsonElement roleRep = await roleResp.Content.ReadFromJsonAsync<JsonElement>(cancellationToken);
            string mappingUrl = $"{baseUrl}/admin/realms/{realm}/users/{userId}/role-mappings/realm";
            using HttpResponseMessage mapResp = await httpClient.PostAsJsonAsync(
                mappingUrl,
                new[] { roleRep },
                cancellationToken);
            mapResp.EnsureSuccessStatusCode();
        }

        // 3. Trigger Keycloak invite email (best-effort if SMTP is not configured locally).
        string executeActionsUrl = $"{baseUrl}/admin/realms/{realm}/users/{userId}/execute-actions-email";
        using HttpResponseMessage emailResp = await httpClient.PutAsJsonAsync(
            executeActionsUrl,
            new[] { "UPDATE_PASSWORD" },
            cancellationToken);

        if (!emailResp.IsSuccessStatusCode)
        {
            logger.LogWarning(
                "Keycloak execute-actions-email returned {StatusCode} for user {UserId} (SMTP may not be configured in dev).",
                (int)emailResp.StatusCode,
                userId);
        }

        return userId;
    }

    private async Task<string> GetServiceAccountTokenAsync(
        string baseUrl,
        string realm,
        string clientId,
        string clientSecret,
        CancellationToken cancellationToken)
    {
        string tokenUrl = $"{baseUrl}/realms/{realm}/protocol/openid-connect/token";
        using FormUrlEncodedContent content = new(new Dictionary<string, string>
        {
            ["grant_type"] = "client_credentials",
            ["client_id"] = clientId,
            ["client_secret"] = clientSecret
        });

        using HttpResponseMessage response = await httpClient.PostAsync(tokenUrl, content, cancellationToken);
        response.EnsureSuccessStatusCode();

        JsonElement payload = await response.Content.ReadFromJsonAsync<JsonElement>(cancellationToken);
        return payload.GetProperty("access_token").GetString()
            ?? throw new InvalidOperationException("Keycloak token response did not include access_token.");
    }

    private string ResolveKeycloakBaseUrl()
    {
        string? explicitUrl = configuration["Keycloak:AdminBaseUrl"];
        if (!string.IsNullOrWhiteSpace(explicitUrl))
        {
            return explicitUrl.TrimEnd('/');
        }

        string? metadata = configuration["Keycloak:MetadataAddress"];
        if (!string.IsNullOrWhiteSpace(metadata) && Uri.TryCreate(metadata, UriKind.Absolute, out Uri? metaUri))
        {
            return $"{metaUri.Scheme}://{metaUri.Authority}";
        }

        string authority = configuration["Keycloak:Authority"] ?? "http://localhost:8082/realms/bookinghub";
        Uri authUri = new(authority);
        return $"{authUri.Scheme}://{authUri.Authority}";
    }
}
