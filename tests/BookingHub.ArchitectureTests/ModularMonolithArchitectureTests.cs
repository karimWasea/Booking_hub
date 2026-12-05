using System.Reflection;
using BookingHub.BuildingBlocks.Application.Abstractions.Messaging;
using BookingHub.BuildingBlocks.Domain.Primitives;
using BookingHub.BuildingBlocks.Web.Endpoints;
using NetArchTest.Rules;
using Shouldly;

namespace BookingHub.ArchitectureTests;

public sealed class ModularMonolithArchitectureTests
{
    private static readonly Assembly BuildingBlocksDomain = typeof(Result).Assembly;
    private static readonly Assembly BuildingBlocksApplication = typeof(IEventBus).Assembly;
    private static readonly Assembly BuildingBlocksInfrastructure = typeof(BookingHub.BuildingBlocks.Infrastructure.DependencyInjection).Assembly;
    private static readonly Assembly BuildingBlocksWeb = typeof(IEndpoint).Assembly;

    private static readonly Assembly CatalogDomain = typeof(BookingHub.Modules.Catalog.Domain.Entities.Hotel).Assembly;
    private static readonly Assembly CatalogApplication = typeof(BookingHub.Modules.Catalog.Application.DependencyInjection).Assembly;
    private static readonly Assembly CatalogInfrastructure = typeof(BookingHub.Modules.Catalog.Infrastructure.DependencyInjection).Assembly;
    private static readonly Assembly CatalogContracts = typeof(BookingHub.Modules.Catalog.Contracts.ICatalogApi).Assembly;
    private static readonly Assembly CatalogApi = typeof(BookingHub.Modules.Catalog.Api.CatalogModule).Assembly;

    private static readonly Assembly BookingDomain = typeof(BookingHub.Modules.Booking.Domain.Entities.Booking).Assembly;
    private static readonly Assembly BookingApplication = typeof(BookingHub.Modules.Booking.Application.DependencyInjection).Assembly;
    private static readonly Assembly BookingInfrastructure = typeof(BookingHub.Modules.Booking.Infrastructure.DependencyInjection).Assembly;
    private static readonly Assembly BookingContracts = typeof(BookingHub.Modules.Booking.Contracts.IBookingApi).Assembly;
    private static readonly Assembly BookingApi = typeof(BookingHub.Modules.Booking.Api.BookingModule).Assembly;

    private static readonly Assembly SearchDomain = typeof(BookingHub.Modules.Search.Domain.Models.HotelListing).Assembly;
    private static readonly Assembly SearchApplication = typeof(BookingHub.Modules.Search.Application.DependencyInjection).Assembly;
    private static readonly Assembly SearchInfrastructure = typeof(BookingHub.Modules.Search.Infrastructure.DependencyInjection).Assembly;
    private static readonly Assembly SearchContracts = typeof(BookingHub.Modules.Search.Contracts.ISearchApi).Assembly;
    private static readonly Assembly SearchApi = typeof(BookingHub.Modules.Search.Api.SearchModule).Assembly;

    private static readonly Assembly NotificationsDomain = typeof(BookingHub.Modules.Notifications.Domain.Entities.NotificationDelivery).Assembly;
    private static readonly Assembly NotificationsApplication = typeof(BookingHub.Modules.Notifications.Application.DependencyInjection).Assembly;
    private static readonly Assembly NotificationsInfrastructure = typeof(BookingHub.Modules.Notifications.Infrastructure.DependencyInjection).Assembly;
    private static readonly Assembly NotificationsContracts = typeof(BookingHub.Modules.Notifications.Contracts.INotificationsApi).Assembly;
    private static readonly Assembly NotificationsApi = typeof(BookingHub.Modules.Notifications.Api.NotificationsModule).Assembly;

    private static readonly Assembly TenantsDomain = typeof(BookingHub.Modules.Tenants.Domain.Entities.Tenant).Assembly;
    private static readonly Assembly TenantsApplication = typeof(BookingHub.Modules.Tenants.Application.DependencyInjection).Assembly;
    private static readonly Assembly TenantsInfrastructure = typeof(BookingHub.Modules.Tenants.Infrastructure.DependencyInjection).Assembly;
    private static readonly Assembly TenantsContracts = typeof(BookingHub.Modules.Tenants.Contracts.ITenantSettingsApi).Assembly;
    private static readonly Assembly TenantsApi = typeof(BookingHub.Modules.Tenants.Api.TenantsModule).Assembly;

    private static readonly (string Name, Assembly[] Internals, string[] ForbiddenOtherInternals)[] ModuleDefinitions =
    [
        (
            "Catalog",
            [CatalogDomain, CatalogApplication, CatalogInfrastructure, CatalogApi],
            [
                "BookingHub.Modules.Booking.Domain", "BookingHub.Modules.Booking.Application", "BookingHub.Modules.Booking.Infrastructure", "BookingHub.Modules.Booking.Api",
                "BookingHub.Modules.Search.Domain", "BookingHub.Modules.Search.Application", "BookingHub.Modules.Search.Infrastructure", "BookingHub.Modules.Search.Api",
                "BookingHub.Modules.Notifications.Domain", "BookingHub.Modules.Notifications.Application", "BookingHub.Modules.Notifications.Infrastructure", "BookingHub.Modules.Notifications.Api"
            ]
        ),
        (
            "Booking",
            [BookingDomain, BookingApplication, BookingInfrastructure, BookingApi],
            [
                "BookingHub.Modules.Catalog.Domain", "BookingHub.Modules.Catalog.Application", "BookingHub.Modules.Catalog.Infrastructure", "BookingHub.Modules.Catalog.Api",
                "BookingHub.Modules.Search.Domain", "BookingHub.Modules.Search.Application", "BookingHub.Modules.Search.Infrastructure", "BookingHub.Modules.Search.Api",
                "BookingHub.Modules.Notifications.Domain", "BookingHub.Modules.Notifications.Application", "BookingHub.Modules.Notifications.Infrastructure", "BookingHub.Modules.Notifications.Api"
            ]
        ),
        (
            "Search",
            [SearchDomain, SearchApplication, SearchInfrastructure, SearchApi],
            [
                "BookingHub.Modules.Catalog.Domain", "BookingHub.Modules.Catalog.Application", "BookingHub.Modules.Catalog.Infrastructure", "BookingHub.Modules.Catalog.Api",
                "BookingHub.Modules.Booking.Domain", "BookingHub.Modules.Booking.Application", "BookingHub.Modules.Booking.Infrastructure", "BookingHub.Modules.Booking.Api",
                "BookingHub.Modules.Notifications.Domain", "BookingHub.Modules.Notifications.Application", "BookingHub.Modules.Notifications.Infrastructure", "BookingHub.Modules.Notifications.Api"
            ]
        ),
        (
            "Notifications",
            [NotificationsDomain, NotificationsApplication, NotificationsInfrastructure, NotificationsApi],
            [
                "BookingHub.Modules.Catalog.Domain", "BookingHub.Modules.Catalog.Application", "BookingHub.Modules.Catalog.Infrastructure", "BookingHub.Modules.Catalog.Api",
                "BookingHub.Modules.Booking.Domain", "BookingHub.Modules.Booking.Application", "BookingHub.Modules.Booking.Infrastructure", "BookingHub.Modules.Booking.Api",
                "BookingHub.Modules.Search.Domain", "BookingHub.Modules.Search.Application", "BookingHub.Modules.Search.Infrastructure", "BookingHub.Modules.Search.Api",
                "BookingHub.Modules.Tenants.Domain", "BookingHub.Modules.Tenants.Application", "BookingHub.Modules.Tenants.Infrastructure", "BookingHub.Modules.Tenants.Api"
            ]
        ),
        (
            "Tenants",
            [TenantsDomain, TenantsApplication, TenantsInfrastructure, TenantsApi],
            [
                "BookingHub.Modules.Catalog.Domain", "BookingHub.Modules.Catalog.Application", "BookingHub.Modules.Catalog.Infrastructure", "BookingHub.Modules.Catalog.Api",
                "BookingHub.Modules.Booking.Domain", "BookingHub.Modules.Booking.Application", "BookingHub.Modules.Booking.Infrastructure", "BookingHub.Modules.Booking.Api",
                "BookingHub.Modules.Search.Domain", "BookingHub.Modules.Search.Application", "BookingHub.Modules.Search.Infrastructure", "BookingHub.Modules.Search.Api",
                "BookingHub.Modules.Notifications.Domain", "BookingHub.Modules.Notifications.Application", "BookingHub.Modules.Notifications.Infrastructure", "BookingHub.Modules.Notifications.Api"
            ]
        )
    ];

    [Fact]
    public void Modules_MustNotReferenceOtherModuleInternals()
    {
        foreach ((string moduleName, Assembly[] internals, string[] forbiddenNamespaces) in ModuleDefinitions)
        {
            TestResult result = Types.InAssemblies(internals)
                .ShouldNot()
                .HaveDependencyOnAny(forbiddenNamespaces)
                .GetResult();

            result.IsSuccessful.ShouldBeTrue(
                $"Module '{moduleName}' leaked dependencies on other module internals: {FormatFailures(result)}");

            // Also enforce at the compiled assembly reference graph level.
            foreach (Assembly assembly in internals)
            {
                string[] referencedNames = assembly.GetReferencedAssemblies()
                    .Select(r => r.Name ?? string.Empty)
                    .ToArray();

                foreach (string forbidden in forbiddenNamespaces)
                {
                    referencedNames.ShouldNotContain(
                        forbidden,
                        $"Assembly '{assembly.GetName().Name}' must not reference '{forbidden}'. Only '*.Contracts' is allowed.");
                }
            }
        }
    }

    [Fact]
    public void DomainAssemblies_MustNotDependOnApplicationInfrastructureApiOrFrameworks()
    {
        Assembly[] domainAssemblies =
        [
            BuildingBlocksDomain,
            CatalogDomain,
            BookingDomain,
            SearchDomain,
            NotificationsDomain,
            TenantsDomain
        ];

        string[] forbidden =
        [
            "Microsoft.EntityFrameworkCore",
            "Npgsql",
            "Microsoft.AspNetCore",
            "FluentValidation",
            "Mediator",
            "BookingHub.BuildingBlocks.Application",
            "BookingHub.BuildingBlocks.Infrastructure",
            "BookingHub.BuildingBlocks.Web",
            "BookingHub.Modules.Catalog.Application",
            "BookingHub.Modules.Catalog.Infrastructure",
            "BookingHub.Modules.Catalog.Api",
            "BookingHub.Modules.Booking.Application",
            "BookingHub.Modules.Booking.Infrastructure",
            "BookingHub.Modules.Booking.Api",
            "BookingHub.Modules.Search.Application",
            "BookingHub.Modules.Search.Infrastructure",
            "BookingHub.Modules.Search.Api",
            "BookingHub.Modules.Notifications.Application",
            "BookingHub.Modules.Notifications.Infrastructure",
            "BookingHub.Modules.Notifications.Api"
        ];

        TestResult result = Types.InAssemblies(domainAssemblies)
            .ShouldNot()
            .HaveDependencyOnAny(forbidden)
            .GetResult();

        result.IsSuccessful.ShouldBeTrue(
            $"Domain layer violated the dependency rule: {FormatFailures(result)}");

        foreach (Assembly domainAssembly in domainAssemblies)
        {
            string[] externalReferences = domainAssembly.GetReferencedAssemblies()
                .Select(r => r.Name ?? string.Empty)
                .Where(name => !name.StartsWith("System", StringComparison.Ordinal) &&
                               name != "netstandard" &&
                               name != "mscorlib" &&
                               name != "BookingHub.BuildingBlocks.Domain")
                .ToArray();

            externalReferences.ShouldBeEmpty(
                $"Domain assembly '{domainAssembly.GetName().Name}' must have zero NuGet/external dependencies, found: {string.Join(", ", externalReferences)}");
        }
    }

    [Fact]
    public void ApplicationAssemblies_MustNotDependOnInfrastructureOrWeb()
    {
        Assembly[] applicationAssemblies =
        [
            BuildingBlocksApplication,
            CatalogApplication,
            BookingApplication,
            SearchApplication,
            NotificationsApplication,
            TenantsApplication
        ];

        string[] forbidden =
        [
            "Microsoft.EntityFrameworkCore",
            "Npgsql",
            "Microsoft.AspNetCore",
            "BookingHub.BuildingBlocks.Infrastructure",
            "BookingHub.BuildingBlocks.Web",
            "BookingHub.Modules.Catalog.Infrastructure",
            "BookingHub.Modules.Catalog.Api",
            "BookingHub.Modules.Booking.Infrastructure",
            "BookingHub.Modules.Booking.Api",
            "BookingHub.Modules.Search.Infrastructure",
            "BookingHub.Modules.Search.Api",
            "BookingHub.Modules.Notifications.Infrastructure",
            "BookingHub.Modules.Notifications.Api"
        ];

        TestResult result = Types.InAssemblies(applicationAssemblies)
            .ShouldNot()
            .HaveDependencyOnAny(forbidden)
            .GetResult();

        result.IsSuccessful.ShouldBeTrue(
            $"Application layer must not depend on Infrastructure or Web: {FormatFailures(result)}");
    }

    [Fact]
    public void BuildingBlocks_MustNotDependOnAnyModule()
    {
        Assembly[] blocks =
        [
            BuildingBlocksDomain,
            BuildingBlocksApplication,
            BuildingBlocksInfrastructure,
            BuildingBlocksWeb
        ];

        TestResult result = Types.InAssemblies(blocks)
            .ShouldNot()
            .HaveDependencyOn("BookingHub.Modules")
            .GetResult();

        result.IsSuccessful.ShouldBeTrue(
            $"BuildingBlocks shared kernel must stay module-agnostic: {FormatFailures(result)}");
    }

    [Fact]
    public void ContractsAssemblies_MustNotDependOnModuleInternals()
    {
        Assembly[] contractAssemblies =
        [
            CatalogContracts,
            BookingContracts,
            SearchContracts,
            NotificationsContracts
        ];

        string[] forbidden =
        [
            "BookingHub.Modules.Catalog.Domain",
            "BookingHub.Modules.Catalog.Application",
            "BookingHub.Modules.Catalog.Infrastructure",
            "BookingHub.Modules.Catalog.Api",
            "BookingHub.Modules.Booking.Domain",
            "BookingHub.Modules.Booking.Application",
            "BookingHub.Modules.Booking.Infrastructure",
            "BookingHub.Modules.Booking.Api",
            "BookingHub.Modules.Search.Domain",
            "BookingHub.Modules.Search.Application",
            "BookingHub.Modules.Search.Infrastructure",
            "BookingHub.Modules.Search.Api",
            "BookingHub.Modules.Notifications.Domain",
            "BookingHub.Modules.Notifications.Application",
            "BookingHub.Modules.Notifications.Infrastructure",
            "BookingHub.Modules.Notifications.Api"
        ];

        TestResult result = Types.InAssemblies(contractAssemblies)
            .ShouldNot()
            .HaveDependencyOnAny(forbidden)
            .GetResult();

        result.IsSuccessful.ShouldBeTrue(
            $"Contracts assemblies must remain decoupled from module internals: {FormatFailures(result)}");
    }

    [Fact]
    public void IntegrationEvents_MustBeSealedAndLiveInContractsAssemblies()
    {
        Assembly[] allSolutionAssemblies =
        [
            CatalogDomain, CatalogApplication, CatalogInfrastructure, CatalogContracts, CatalogApi,
            BookingDomain, BookingApplication, BookingInfrastructure, BookingContracts, BookingApi,
            SearchDomain, SearchApplication, SearchInfrastructure, SearchContracts, SearchApi,
            NotificationsDomain, NotificationsApplication, NotificationsInfrastructure, NotificationsContracts, NotificationsApi
        ];

        Type[] eventTypes = allSolutionAssemblies
            .SelectMany(a => a.GetTypes())
            .Where(t => t is { IsClass: true, IsAbstract: false } &&
                        typeof(IIntegrationEvent).IsAssignableFrom(t))
            .ToArray();

        eventTypes.ShouldNotBeEmpty();

        foreach (Type eventType in eventTypes)
        {
            eventType.IsSealed.ShouldBeTrue($"Integration event '{eventType.FullName}' should be sealed.");
            eventType.Assembly.GetName().Name!.EndsWith(".Contracts", StringComparison.Ordinal)
                .ShouldBeTrue($"Integration event '{eventType.FullName}' must live in a '*.Contracts' assembly.");
        }
    }

    [Fact]
    public void Endpoints_MustResideInModuleApiAssemblies()
    {
        Assembly[] allModuleAssemblies =
        [
            CatalogDomain, CatalogApplication, CatalogInfrastructure, CatalogContracts, CatalogApi,
            BookingDomain, BookingApplication, BookingInfrastructure, BookingContracts, BookingApi,
            SearchDomain, SearchApplication, SearchInfrastructure, SearchContracts, SearchApi,
            NotificationsDomain, NotificationsApplication, NotificationsInfrastructure, NotificationsContracts, NotificationsApi
        ];

        Type[] endpoints = allModuleAssemblies
            .SelectMany(a => a.GetTypes())
            .Where(t => t is { IsClass: true, IsAbstract: false } &&
                        typeof(IEndpoint).IsAssignableFrom(t))
            .ToArray();

        endpoints.ShouldNotBeEmpty();

        foreach (Type endpoint in endpoints)
        {
            endpoint.Assembly.GetName().Name!.EndsWith(".Api", StringComparison.Ordinal)
                .ShouldBeTrue($"Endpoint '{endpoint.FullName}' must live in a '*.Api' assembly.");
        }
    }

    private static string FormatFailures(TestResult result) =>
        result.FailingTypeNames is { Count: > 0 }
            ? string.Join(", ", result.FailingTypeNames)
            : "unknown";
}
