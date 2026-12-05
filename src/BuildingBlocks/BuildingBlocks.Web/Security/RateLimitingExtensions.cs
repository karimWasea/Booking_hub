using System.Diagnostics;
using System.Globalization;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace BookingHub.BuildingBlocks.Web.Security;

public sealed class TenantRateLimitingOptions
{
    public const string SectionName = "RateLimiting";

    /// <summary>
    /// Maximum number of requests allowed per tenant (or anonymous IP) per window.
    /// Defaults to 100 requests per minute (T60).
    /// </summary>
    public int PermitLimitPerMinute { get; set; } = 100;

    /// <summary>
    /// Window duration in seconds (default 60s).
    /// </summary>
    public int WindowSeconds { get; set; } = 60;

    public bool Enabled { get; set; } = true;
}

public static class RateLimitingExtensions
{
    /// <summary>
    /// Configures ASP.NET Core partitioned rate limiting keyed per <c>tenant_id</c> claim
    /// (falling back to authenticated subject or remote IP), returning RFC 7807 429 ProblemDetails (T60).
    /// </summary>
    public static IServiceCollection AddPerTenantRateLimiting(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        TenantRateLimitingOptions settings = configuration
            .GetSection(TenantRateLimitingOptions.SectionName)
            .Get<TenantRateLimitingOptions>() ?? new TenantRateLimitingOptions();

        services.AddRateLimiter(options =>
        {
            options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;

            options.OnRejected = async (context, cancellationToken) =>
            {
                context.HttpContext.Response.StatusCode = StatusCodes.Status429TooManyRequests;

                int retryAfterSeconds = settings.WindowSeconds;
                if (context.Lease.TryGetMetadata(MetadataName.RetryAfter, out TimeSpan retryAfter))
                {
                    retryAfterSeconds = Math.Max(1, (int)Math.Ceiling(retryAfter.TotalSeconds));
                }

                context.HttpContext.Response.Headers.RetryAfter =
                    retryAfterSeconds.ToString(CultureInfo.InvariantCulture);

                ProblemDetails problem = new()
                {
                    Status = StatusCodes.Status429TooManyRequests,
                    Title = "Too Many Requests",
                    Detail = $"Rate limit exceeded ({settings.PermitLimitPerMinute} requests per {settings.WindowSeconds}s). Retry after {retryAfterSeconds} seconds.",
                    Type = "https://tools.ietf.org/html/rfc6585#section-4",
                    Instance = $"{context.HttpContext.Request.Method} {context.HttpContext.Request.Path}"
                };
                problem.Extensions["errorCode"] = "RateLimit.Exceeded";
                problem.Extensions["retryAfterSeconds"] = retryAfterSeconds;
                problem.Extensions["traceId"] = Activity.Current?.Id ?? context.HttpContext.TraceIdentifier;

                await context.HttpContext.Response.WriteAsJsonAsync(
                    problem,
                    options: null,
                    contentType: "application/problem+json",
                    cancellationToken: cancellationToken);
            };

            options.GlobalLimiter = PartitionedRateLimiter.Create<HttpContext, string>(httpContext =>
            {
                if (!settings.Enabled)
                {
                    return RateLimitPartition.GetNoLimiter("disabled");
                }

                // Always allow health probes and OpenAPI docs without rate-limit interference.
                PathString path = httpContext.Request.Path;
                if (path.StartsWithSegments("/health") ||
                    path.StartsWithSegments("/openapi") ||
                    path.StartsWithSegments("/scalar"))
                {
                    return RateLimitPartition.GetNoLimiter("system");
                }

                string? tenantId = httpContext.User.FindFirst(TenantResolutionMiddleware.TenantIdClaimType)?.Value;
                string partitionKey = !string.IsNullOrWhiteSpace(tenantId)
                    ? $"tenant:{tenantId}"
                    : httpContext.User.Identity?.IsAuthenticated == true
                        ? $"user:{httpContext.User.FindFirst("sub")?.Value ?? "auth"}"
                        : $"ip:{httpContext.Connection.RemoteIpAddress?.ToString() ?? "local"}";

                return RateLimitPartition.GetFixedWindowLimiter(
                    partitionKey,
                    _ => new FixedWindowRateLimiterOptions
                    {
                        PermitLimit = Math.Max(1, settings.PermitLimitPerMinute),
                        Window = TimeSpan.FromSeconds(Math.Max(1, settings.WindowSeconds)),
                        QueueLimit = 0,
                        AutoReplenishment = true
                    });
            });
        });

        return services;
    }
}
