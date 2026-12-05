using System.Diagnostics;
using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.Tokens;

namespace BookingHub.BuildingBlocks.Web.Security;

public static class AuthenticationExtensions
{
    /// <summary>
    /// Registers Keycloak JWT Bearer authentication (validating issuer, audience, lifetime,
    /// and signing keys), Keycloak realm-role claim transformation, RFC 7807 ProblemDetails
    /// responses for 401/403, and BookingHub authorization policies.
    /// </summary>
    public static IServiceCollection AddKeycloakAuthentication(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        services
            .AddOptions<KeycloakOptions>()
            .Bind(configuration.GetSection(KeycloakOptions.SectionName))
            .ValidateDataAnnotations()
            .ValidateOnStart();

        KeycloakOptions keycloak = configuration
            .GetSection(KeycloakOptions.SectionName)
            .Get<KeycloakOptions>() ?? new KeycloakOptions();

        string[] validIssuers = keycloak.ValidIssuers.Length > 0
            ? keycloak.ValidIssuers
            : [keycloak.Authority];

        services.AddTransient<IClaimsTransformation, KeycloakRealmRoleClaimsTransformation>();

        services
            .AddAuthentication(options =>
            {
                options.DefaultAuthenticateScheme = JwtBearerDefaults.AuthenticationScheme;
                options.DefaultChallengeScheme = JwtBearerDefaults.AuthenticationScheme;
                options.DefaultForbidScheme = JwtBearerDefaults.AuthenticationScheme;
            })
            .AddJwtBearer(options =>
            {
                options.Authority = keycloak.Authority;
                if (!string.IsNullOrWhiteSpace(keycloak.MetadataAddress))
                {
                    options.MetadataAddress = keycloak.MetadataAddress;
                }

                options.Audience = keycloak.Audience;
                options.RequireHttpsMetadata = keycloak.RequireHttpsMetadata;
                options.MapInboundClaims = false;

                options.TokenValidationParameters = new TokenValidationParameters
                {
                    ValidateIssuer = true,
                    ValidIssuers = validIssuers,
                    ValidateAudience = true,
                    ValidAudience = keycloak.Audience,
                    ValidateLifetime = true,
                    RequireExpirationTime = true,
                    ValidateIssuerSigningKey = true,
                    ClockSkew = TimeSpan.FromSeconds(30),
                    NameClaimType = "preferred_username",
                    RoleClaimType = ClaimTypes.Role
                };

                options.Events = new JwtBearerEvents
                {
                    OnChallenge = async context =>
                    {
                        context.HandleResponse();
                        context.Response.StatusCode = StatusCodes.Status401Unauthorized;
                        context.Response.ContentType = "application/problem+json";

                        ProblemDetails problem = new()
                        {
                            Status = StatusCodes.Status401Unauthorized,
                            Title = "Unauthorized",
                            Detail = string.IsNullOrWhiteSpace(context.ErrorDescription)
                                ? "A valid Bearer access token is required to access this resource."
                                : context.ErrorDescription,
                            Type = "https://tools.ietf.org/html/rfc9110#section-15.5.2",
                            Instance = $"{context.Request.Method} {context.Request.Path}"
                        };
                        problem.Extensions["traceId"] =
                            Activity.Current?.Id ?? context.HttpContext.TraceIdentifier;

                        await context.Response.WriteAsJsonAsync(
                            problem,
                            options: null,
                            contentType: "application/problem+json");
                    },
                    OnForbidden = async context =>
                    {
                        context.Response.StatusCode = StatusCodes.Status403Forbidden;
                        context.Response.ContentType = "application/problem+json";

                        ProblemDetails problem = new()
                        {
                            Status = StatusCodes.Status403Forbidden,
                            Title = "Forbidden",
                            Detail = "You do not have the required role or permission to perform this action.",
                            Type = "https://tools.ietf.org/html/rfc9110#section-15.5.4",
                            Instance = $"{context.Request.Method} {context.Request.Path}"
                        };
                        problem.Extensions["traceId"] =
                            Activity.Current?.Id ?? context.HttpContext.TraceIdentifier;

                        await context.Response.WriteAsJsonAsync(
                            problem,
                            options: null,
                            contentType: "application/problem+json");
                    }
                };
            });

        services.AddAuthorizationBuilder()
            .AddPolicy(BookingHubPolicies.Authenticated, policy =>
                policy.RequireAuthenticatedUser())
            .AddPolicy(BookingHubPolicies.PlatformAdmin, policy =>
                policy.RequireAuthenticatedUser()
                      .RequireRole(BookingHubRoles.PlatformAdmin))
            .AddPolicy(BookingHubPolicies.CatalogAdmin, policy =>
                policy.RequireAuthenticatedUser()
                      .RequireRole(BookingHubRoles.PlatformAdmin))
            .AddPolicy(BookingHubPolicies.TenantAdmin, policy =>
                policy.RequireAuthenticatedUser()
                      .RequireRole(BookingHubRoles.TenantAdmin, BookingHubRoles.PlatformAdmin))
            .AddPolicy(BookingHubPolicies.BookingAccess, policy =>
                policy.RequireAuthenticatedUser()
                      .RequireRole(
                          BookingHubRoles.PlatformAdmin,
                          BookingHubRoles.TenantAdmin,
                          BookingHubRoles.Agent,
                          BookingHubRoles.Guest));

        return services;
    }
}
