using System.Diagnostics;
using System.Text.Json.Serialization;
using BookingHub.Api.OpenApi;
using BookingHub.BuildingBlocks.Application;
using BookingHub.BuildingBlocks.Application.Common.Behaviors;
using BookingHub.BuildingBlocks.Infrastructure;
using BookingHub.BuildingBlocks.Infrastructure.Persistence;
using BookingHub.BuildingBlocks.Web.Endpoints;
using BookingHub.BuildingBlocks.Web.Middleware;
using BookingHub.BuildingBlocks.Web.Security;
using BookingHub.Modules.Booking.Api;
using BookingHub.Modules.Catalog.Api;
using BookingHub.Modules.Notifications.Api;
using BookingHub.Modules.Search.Api;
using BookingHub.Modules.Tenants.Api;
using Mediator;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Scalar.AspNetCore;
using Serilog;
using Serilog.Formatting.Compact;

var builder = WebApplication.CreateBuilder(args);

string? port = Environment.GetEnvironmentVariable("PORT");
if (!string.IsNullOrWhiteSpace(port) &&
    string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("ASPNETCORE_URLS")))
{
    builder.WebHost.UseUrls($"http://+:{port.Trim()}");
}

builder.Host.UseSerilog((context, services, loggerConfiguration) =>
    loggerConfiguration
        .ReadFrom.Configuration(context.Configuration)
        .ReadFrom.Services(services)
        .Enrich.FromLogContext()
        .WriteTo.Console(new CompactJsonFormatter()));

builder.Services.AddBuildingBlocksApplication();
builder.Services.AddBuildingBlocksInfrastructure(builder.Configuration);

builder.Services.AddCatalogModule(builder.Configuration);
builder.Services.AddBookingModule(builder.Configuration);
builder.Services.AddSearchModule(builder.Configuration);
builder.Services.AddNotificationsModule(builder.Configuration);
builder.Services.AddTenantsModule(builder.Configuration);

string[] allowedCorsOrigins = builder.Configuration.GetSection("Cors:AllowedOrigins").Get<string[]>()
    ?? ["http://localhost:4200", "https://localhost:4200"];

builder.Services.AddCors(options =>
{
    options.AddPolicy("Frontend", policy =>
        policy.WithOrigins(allowedCorsOrigins)
            .AllowAnyHeader()
            .AllowAnyMethod());
});

builder.Services.AddProblemDetails(options =>
{
    options.CustomizeProblemDetails = context =>
    {
        context.ProblemDetails.Instance ??=
            $"{context.HttpContext.Request.Method} {context.HttpContext.Request.Path}";
        context.ProblemDetails.Extensions["traceId"] ??=
            Activity.Current?.Id ?? context.HttpContext.TraceIdentifier;
    };
});
builder.Services.AddExceptionHandler<GlobalExceptionHandler>();

builder.Services.AddMediator(options =>
{
    options.ServiceLifetime = ServiceLifetime.Scoped;
    options.Assemblies =
    [
        typeof(BookingHub.Modules.Catalog.Application.DependencyInjection).Assembly,
        typeof(BookingHub.Modules.Booking.Application.DependencyInjection).Assembly,
        typeof(BookingHub.Modules.Search.Application.DependencyInjection).Assembly,
        typeof(BookingHub.Modules.Notifications.Application.DependencyInjection).Assembly,
        typeof(BookingHub.Modules.Tenants.Application.DependencyInjection).Assembly
    ];

    options.PipelineBehaviors =
    [
        typeof(LoggingBehavior<,>),
        typeof(ValidationBehavior<,>),
        typeof(CachingBehavior<,>),
        typeof(TransactionBehavior<,>)
    ];
});

builder.Services.AddKeycloakAuthentication(builder.Configuration);
builder.Services.AddPerTenantRateLimiting(builder.Configuration);

builder.Services.ConfigureHttpJsonOptions(options =>
{
    options.SerializerOptions.Converters.Add(new JsonStringEnumConverter());
});

builder.Services.AddOpenApi(options =>
{
    options.AddDocumentTransformer<OAuth2SecurityDocumentTransformer>();
});

var app = builder.Build();

bool autoMigrate = builder.Configuration.GetValue<bool?>("Database:AutoMigrate")
    ?? app.Environment.IsDevelopment();
bool seedOnStartup = builder.Configuration.GetValue<bool?>("Database:Seed")
    ?? app.Environment.IsDevelopment();
bool openApiEnabled = builder.Configuration.GetValue<bool?>("OpenApi:Enabled")
    ?? app.Environment.IsDevelopment();

if (autoMigrate)
{
    using IServiceScope scope = app.Services.CreateScope();

    foreach (IModuleMigrationRunner migrationRunner in scope.ServiceProvider.GetServices<IModuleMigrationRunner>())
    {
        await migrationRunner.MigrateAsync();
    }

    if (seedOnStartup)
    {
        foreach (IModuleDataSeeder seeder in scope.ServiceProvider
                     .GetServices<IModuleDataSeeder>()
                     .OrderBy(s => s.Order))
        {
            await seeder.SeedAsync();
        }
    }
}

app.UseSerilogRequestLogging(options =>
{
    options.MessageTemplate =
        "HTTP {RequestMethod} {RequestPath} responded {StatusCode} in {Elapsed:0.0000} ms [requestId={RequestId}]";

    options.EnrichDiagnosticContext = (diagnosticContext, httpContext) =>
    {
        diagnosticContext.Set("RequestId", httpContext.TraceIdentifier);
        diagnosticContext.Set("TraceId", Activity.Current?.Id ?? httpContext.TraceIdentifier);
        diagnosticContext.Set("ClientIp", httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown");
        diagnosticContext.Set("UserAgent", httpContext.Request.Headers.UserAgent.ToString());
    };
});

app.UseExceptionHandler();
app.UseStatusCodePages();

if (app.Environment.IsProduction() &&
    builder.Configuration.GetValue<bool>("HttpsRedirection:Enabled"))
{
    app.UseHttpsRedirection();
}

string? webRoot = app.Environment.WebRootPath;
bool hasSpa = !string.IsNullOrEmpty(webRoot) && File.Exists(Path.Combine(webRoot, "index.html"));

if (hasSpa)
{
    app.UseDefaultFiles();
    app.UseStaticFiles();
}

app.Use(async (context, next) =>
{
    if (context.Request.Path.StartsWithSegments("/api", out PathString remainder) &&
        remainder.HasValue)
    {
        context.Request.Path = remainder;
    }

    await next();
});

app.UseRouting();
app.UseCors("Frontend");
app.UseAuthentication();
app.UseAuthorization();
app.UseTenantResolution();
app.UseRateLimiter();

if (openApiEnabled)
{
    KeycloakOptions keycloakOptions = builder.Configuration
        .GetSection(KeycloakOptions.SectionName)
        .Get<KeycloakOptions>() ?? new KeycloakOptions();

    app.MapOpenApi().AllowAnonymous();
    app.MapScalarApiReference(options =>
    {
        options
            .WithTitle("BookingHub API")
            .AddPreferredSecuritySchemes("OAuth2")
            .AddAuthorizationCodeFlow("OAuth2", flow =>
            {
                flow.ClientId = keycloakOptions.ClientId;
                flow.Pkce = Pkce.Sha256;
                flow.SelectedScopes = ["openid", "profile", "email"];
            });
    }).AllowAnonymous();
}

app.MapHealthChecks("/health/live", new HealthCheckOptions
{
    Predicate = _ => false
});
app.MapHealthChecks("/health/ready", new HealthCheckOptions
{
    Predicate = check => check.Tags.Contains("ready")
});

app.MapEndpoints();

if (hasSpa)
{
    app.MapFallbackToFile("index.html");
}

app.Run();

public partial class Program { }
