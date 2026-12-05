using System.Security.Claims;
using System.Text.Json;
using Microsoft.AspNetCore.Authentication;

namespace BookingHub.BuildingBlocks.Web.Security;

/// <summary>
/// Extracts Keycloak realm roles from the <c>realm_access</c> JSON claim
/// (<c>{"roles":["platform-admin","agent"]}</c>) and projects them into standard
/// <see cref="ClaimTypes.Role"/> claims so ASP.NET Core role policies work seamlessly.
/// </summary>
public sealed class KeycloakRealmRoleClaimsTransformation : IClaimsTransformation
{
    private const string RealmAccessClaimType = "realm_access";

    public Task<ClaimsPrincipal> TransformAsync(ClaimsPrincipal principal)
    {
        if (principal.Identity is not ClaimsIdentity identity || !identity.IsAuthenticated)
        {
            return Task.FromResult(principal);
        }

        string? realmAccessJson = identity.FindFirst(RealmAccessClaimType)?.Value;
        if (string.IsNullOrWhiteSpace(realmAccessJson))
        {
            return Task.FromResult(principal);
        }

        try
        {
            using JsonDocument doc = JsonDocument.Parse(realmAccessJson);
            if (!doc.RootElement.TryGetProperty("roles", out JsonElement rolesElement) ||
                rolesElement.ValueKind != JsonValueKind.Array)
            {
                return Task.FromResult(principal);
            }

            foreach (JsonElement roleElement in rolesElement.EnumerateArray())
            {
                string? role = roleElement.GetString();
                if (!string.IsNullOrWhiteSpace(role) &&
                    !identity.HasClaim(ClaimTypes.Role, role))
                {
                    identity.AddClaim(new Claim(ClaimTypes.Role, role));
                }
            }
        }
        catch (JsonException)
        {
            // Ignore malformed realm_access payloads; token remains valid without extra roles.
        }

        return Task.FromResult(principal);
    }
}
