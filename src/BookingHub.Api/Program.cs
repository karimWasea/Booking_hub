using System.Diagnostics;
using System.Text.Json.Serialization;
using BookingHub.Api.Endpoints;
using BookingHub.Api.Middleware;
using BookingHub.Application;
using BookingHub.Application.Common.Behaviors;
using BookingHub.Infrastructure;
using BookingHub.Infrastructure.Data;
using Mediator;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.EntityFrameworkCore;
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

builder.Services.AddApplication(builder.Configuration);
builder.Services.AddInfrastructure(builder.Configuration);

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
    // Handlers depend on the scoped DbContext, so the mediator and handlers must be scoped too.
    options.ServiceLifetime = ServiceLifetime.Scoped;
    options.Assemblies = [typeof(BookingHub.Application.DependencyInjection).Assembly];

    // Outer-to-inner order: log every request, validate before the handler, cache successful
    // queries, and wrap only commands in a database transaction.
    options.PipelineBehaviors =
    [
        typeof(LoggingBehavior<,>),
        typeof(ValidationBehavior<,>),
        typeof(CachingBehavior<,>),
        typeof(TransactionBehavior<,>)
    ];
});

builder.Services.AddAuthorization();

builder.Services.ConfigureHttpJsonOptions(options =>
{
    options.SerializerOptions.Converters.Add(new JsonStringEnumConverter());
});

builder.Services.AddEndpoints(typeof(Program).Assembly);
builder.Services.AddOpenApi();

builder.Services.AddHealthChecks()
    .AddDbContextCheck<AppDbContext>("postgres", tags: ["ready"]);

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
    AppDbContext dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
    await dbContext.Database.MigrateAsync();

    if (seedOnStartup)
    {
        await DbSeeder.SeedAsync(dbContext);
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
app.UseAuthorization();

if (openApiEnabled)
{
    app.MapOpenApi();
    app.MapScalarApiReference(options =>
    {
        options.WithTitle("BookingHub API");
    });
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
