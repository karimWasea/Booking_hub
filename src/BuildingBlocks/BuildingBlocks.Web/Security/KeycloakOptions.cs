using System.ComponentModel.DataAnnotations;

namespace BookingHub.BuildingBlocks.Web.Security;

/// <summary>
/// Typed configuration for Keycloak OpenID Connect / JWT Bearer validation (T52).
/// Bound from the "Keycloak" configuration section and validated at startup.
/// </summary>
public sealed class KeycloakOptions
{
    public const string SectionName = "Keycloak";

    /// <summary>
    /// Public Keycloak realm authority URL (used by browsers/Scalar UI and as default valid issuer),
    /// e.g. <c>http://localhost:8082/realms/bookinghub</c>.
    /// </summary>
    [Required]
    [Url]
    public string Authority { get; set; } = "http://localhost:8082/realms/bookinghub";

    /// <summary>
    /// Optional internal OIDC discovery metadata URL when the API runs inside Docker
    /// and reaches Keycloak over the internal bridge network, e.g.
    /// <c>http://keycloak:8080/realms/bookinghub/.well-known/openid-configuration</c>.
    /// </summary>
    public string? MetadataAddress { get; set; }

    /// <summary>
    /// Expected JWT audience (<c>aud</c> claim), matching the confidential API client in Keycloak.
    /// </summary>
    [Required]
    public string Audience { get; set; } = "bookinghub-api";

    /// <summary>
    /// Public OAuth2 PKCE client ID used by Scalar OpenAPI UI and the Angular SPA.
    /// </summary>
    [Required]
    public string ClientId { get; set; } = "bookinghub-web";

    /// <summary>
    /// Enforces HTTPS for OIDC metadata discovery. Set to <c>false</c> only in local development.
    /// </summary>
    public bool RequireHttpsMetadata { get; set; } = true;

    /// <summary>
    /// Optional explicit list of accepted JWT issuers (<c>iss</c> claim).
    /// Defaults to <see cref="Authority"/> when empty.
    /// </summary>
    public string[] ValidIssuers { get; set; } = [];

    /// <summary>
    /// Returns the OAuth2 authorization endpoint URL for interactive PKCE login.
    /// </summary>
    public string GetAuthorizationUrl() =>
        $"{Authority.TrimEnd('/')}/protocol/openid-connect/auth";

    /// <summary>
    /// Returns the OAuth2 token endpoint URL for PKCE code exchange and client credentials.
    /// </summary>
    public string GetTokenUrl() =>
        $"{Authority.TrimEnd('/')}/protocol/openid-connect/token";
}
