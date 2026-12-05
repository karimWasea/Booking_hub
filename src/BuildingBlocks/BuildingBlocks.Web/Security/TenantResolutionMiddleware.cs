using System.Diagnostics;
using System.Security.Claims;
using BookingHub.BuildingBlocks.Application.Abstractions.Security;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging;

namespace BookingHub.BuildingBlocks.Web.Security;

/// <summary>
/// Resolves <see cref="ITenantContext"/> from the authenticated user's <c>tenant_id</c> JWT claim,
/// enriches structured logs with <c>TenantId</c>, and rejects authenticated requests to
/// tenant-scoped endpoints when no tenant is present (T56).
/// </summary>
public sealed class TenantResolutionMiddleware(
    RequestDelegate next,
    ILogger<TenantResolutionMiddleware> logger)
{
    public const string TenantIdClaimType = "tenant_id";

    public async Task InvokeAsync(HttpContext context, ITenantContext tenantContext)
    {
        ClaimsPrincipal user = context.User;
        bool isAuthenticated = user.Identity?.IsAuthenticated == true;
        bool isPlatformAdmin = isAuthenticated && user.IsInRole(BookingHubRoles.PlatformAdmin);
        string? userId = user.FindFirst("sub")?.Value ?? user.FindFirst(ClaimTypes.NameIdentifier)?.Value;

        Guid? tenantId = null;
        string? rawTenantId = user.FindFirst(TenantIdClaimType)?.Value;
        if (Guid.TryParse(rawTenantId, out Guid parsed) && parsed != Guid.Empty)
        {
            tenantId = parsed;
        }

        tenantContext.Set(tenantId, isPlatformAdmin, userId);

        Endpoint? endpoint = context.GetEndpoint();
        bool allowsAnonymous = endpoint?.Metadata.GetMetadata<IAllowAnonymous>() is not null;
        bool isPlatformScoped = endpoint?.Metadata.GetMetadata<PlatformScopeMetadata>() is not null;
        bool requiresAuth = endpoint?.Metadata.GetMetadata<IAuthorizeData>() is not null;

        if (isAuthenticated && requiresAuth && !allowsAnonymous && !isPlatformScoped && !isPlatformAdmin && !tenantContext.HasTenant)
        {
            context.Response.StatusCode = StatusCodes.Status403Forbidden;

            ProblemDetails problem = new()
            {
                Status = StatusCodes.Status403Forbidden,
                Title = "Tenant Required",
                Detail = "A valid 'tenant_id' claim is required to access this tenant-scoped resource.",
                Type = "https://tools.ietf.org/html/rfc9110#section-15.5.4",
                Instance = $"{context.Request.Method} {context.Request.Path}"
            };
            problem.Extensions["errorCode"] = "Tenant.Required";
            problem.Extensions["traceId"] = Activity.Current?.Id ?? context.TraceIdentifier;

            await context.Response.WriteAsJsonAsync(
                problem,
                options: null,
                contentType: "application/problem+json");
            return;
        }

        using IDisposable? logScope = logger.BeginScope(new Dictionary<string, object?>
        {
            ["TenantId"] = tenantId?.ToString() ?? (isPlatformAdmin ? "platform-admin" : "anonymous")
        });

        await next(context);
    }
}

public static class TenantMiddlewareExtensions
{
    public static IApplicationBuilder UseTenantResolution(this IApplicationBuilder app) =>
        app.UseMiddleware<TenantResolutionMiddleware>();
}
