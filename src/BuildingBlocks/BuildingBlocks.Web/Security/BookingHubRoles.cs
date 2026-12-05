namespace BookingHub.BuildingBlocks.Web.Security;

/// <summary>
/// Canonical realm role names configured in Keycloak (<c>infra/keycloak/realm.json</c>).
/// </summary>
public static class BookingHubRoles
{
    public const string PlatformAdmin = "platform-admin";
    public const string TenantAdmin = "tenant-admin";
    public const string Agent = "agent";
    public const string Guest = "guest";
}

/// <summary>
/// Named ASP.NET Core authorization policies shared across modules (T53).
/// </summary>
public static class BookingHubPolicies
{
    /// <summary>
    /// Any authenticated user with a valid JWT.
    /// </summary>
    public const string Authenticated = "Authenticated";

    /// <summary>
    /// Platform-wide administration (onboarding tenants, managing global catalog).
    /// Restricted to <see cref="BookingHubRoles.PlatformAdmin"/>.
    /// </summary>
    public const string PlatformAdmin = "PlatformAdmin";

    /// <summary>
    /// Catalog write operations (create/update/delete hotels and room types).
    /// Restricted to <see cref="BookingHubRoles.PlatformAdmin"/>.
    /// </summary>
    public const string CatalogAdmin = "CatalogAdmin";

    /// <summary>
    /// Tenant administration (inviting agency members, managing per-tenant currency and markup).
    /// Restricted to <see cref="BookingHubRoles.TenantAdmin"/> and <see cref="BookingHubRoles.PlatformAdmin"/>.
    /// </summary>
    public const string TenantAdmin = "TenantAdmin";

    /// <summary>
    /// Booking operations (create, read, cancel, complete bookings).
    /// Allowed for platform admins, tenant admins, agents, and guests.
    /// </summary>
    public const string BookingAccess = "BookingAccess";
}

/// <summary>
/// Endpoint metadata marker indicating that an endpoint operates at platform scope
/// and does not require a <c>tenant_id</c> claim (T56).
/// </summary>
public sealed class PlatformScopeMetadata;
