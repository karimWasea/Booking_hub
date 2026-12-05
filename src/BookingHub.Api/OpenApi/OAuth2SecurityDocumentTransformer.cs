using BookingHub.BuildingBlocks.Web.Security;
using Microsoft.AspNetCore.OpenApi;
using Microsoft.Extensions.Options;
using Microsoft.OpenApi;

namespace BookingHub.Api.OpenApi;

/// <summary>
/// Enriches the generated OpenAPI document with Keycloak OAuth2 (Authorization Code + PKCE)
/// and Bearer JWT security schemes so Scalar UI can sign in interactively (T52).
/// </summary>
internal sealed class OAuth2SecurityDocumentTransformer(
    IOptions<KeycloakOptions> keycloakOptions) : IOpenApiDocumentTransformer
{
    public Task TransformAsync(
        OpenApiDocument document,
        OpenApiDocumentTransformerContext context,
        CancellationToken cancellationToken)
    {
        KeycloakOptions keycloak = keycloakOptions.Value;

        document.Components ??= new OpenApiComponents();
        document.Components.SecuritySchemes ??= new Dictionary<string, IOpenApiSecurityScheme>();

        document.Components.SecuritySchemes["OAuth2"] = new OpenApiSecurityScheme
        {
            Type = SecuritySchemeType.OAuth2,
            Description = "Keycloak OAuth2 Authorization Code Flow with PKCE",
            Flows = new OpenApiOAuthFlows
            {
                AuthorizationCode = new OpenApiOAuthFlow
                {
                    AuthorizationUrl = new Uri(keycloak.GetAuthorizationUrl()),
                    TokenUrl = new Uri(keycloak.GetTokenUrl()),
                    Scopes = new Dictionary<string, string>
                    {
                        ["openid"] = "OpenID Connect identity",
                        ["profile"] = "User profile claims",
                        ["email"] = "User email address"
                    }
                }
            }
        };

        document.Components.SecuritySchemes["Bearer"] = new OpenApiSecurityScheme
        {
            Type = SecuritySchemeType.Http,
            Scheme = "bearer",
            BearerFormat = "JWT",
            Description = "Paste a Keycloak JWT access token"
        };

        return Task.CompletedTask;
    }
}
