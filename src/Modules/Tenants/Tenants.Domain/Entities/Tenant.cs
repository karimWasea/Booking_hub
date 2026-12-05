using System.Text.RegularExpressions;
using BookingHub.BuildingBlocks.Domain.Primitives;
using BookingHub.Modules.Tenants.Domain.Events;
using BookingHub.Modules.Tenants.Domain.Identifiers;

namespace BookingHub.Modules.Tenants.Domain.Entities;

public enum TenantStatus
{
    Active = 0,
    Suspended = 1
}

public enum TenantPlan
{
    Starter = 0,
    Professional = 1,
    Enterprise = 2
}

/// <summary>
/// Per-tenant commercial and localization settings (T59).
/// </summary>
public sealed class TenantSettings
{
    public const int MaxCurrencyLength = 3;
    public const int MaxLanguageLength = 10;
    public const int MaxProvidersLength = 500;

    private TenantSettings()
    {
    }

    private TenantSettings(string currency, decimal markupPercent, string language, string enabledProviders)
    {
        Currency = currency;
        MarkupPercent = markupPercent;
        Language = language;
        EnabledProviders = enabledProviders;
    }

    public string Currency { get; private set; } = "USD";

    public decimal MarkupPercent { get; private set; }

    public string Language { get; private set; } = "en";

    /// <summary>
    /// Comma-separated list of enabled supplier/provider codes (e.g. "direct,hotelbeds").
    /// </summary>
    public string EnabledProviders { get; private set; } = "direct";

    public static TenantSettings Default() => new("USD", 0m, "en", "direct");

    public static Result<TenantSettings> Create(
        string currency,
        decimal markupPercent,
        string language,
        IReadOnlyCollection<string> enabledProviders)
    {
        string normalizedCurrency = (currency ?? string.Empty).Trim().ToUpperInvariant();
        if (normalizedCurrency.Length != 3 || !normalizedCurrency.All(char.IsAsciiLetter))
        {
            return Result<TenantSettings>.Failure(Error.Validation(
                "TenantSettings.InvalidCurrency",
                nameof(Currency),
                "Currency must be a 3-letter ISO code (e.g., USD, EUR, EGP)."));
        }

        if (markupPercent < 0m || markupPercent > 100m)
        {
            return Result<TenantSettings>.Failure(Error.Validation(
                "TenantSettings.InvalidMarkup",
                nameof(MarkupPercent),
                "MarkupPercent must be between 0 and 100."));
        }

        string normalizedLanguage = (language ?? string.Empty).Trim().ToLowerInvariant();
        if (string.IsNullOrWhiteSpace(normalizedLanguage) || normalizedLanguage.Length > MaxLanguageLength)
        {
            return Result<TenantSettings>.Failure(Error.Validation(
                "TenantSettings.InvalidLanguage",
                nameof(Language),
                $"Language is required and cannot exceed {MaxLanguageLength} characters."));
        }

        string joinedProviders = string.Join(
            ',',
            (enabledProviders ?? ["direct"])
                .Select(p => p.Trim().ToLowerInvariant())
                .Where(p => !string.IsNullOrWhiteSpace(p))
                .Distinct(StringComparer.Ordinal));

        if (string.IsNullOrWhiteSpace(joinedProviders))
        {
            joinedProviders = "direct";
        }

        if (joinedProviders.Length > MaxProvidersLength)
        {
            return Result<TenantSettings>.Failure(Error.Validation(
                "TenantSettings.InvalidProviders",
                nameof(EnabledProviders),
                $"EnabledProviders cannot exceed {MaxProvidersLength} characters."));
        }

        return Result<TenantSettings>.Success(new TenantSettings(
            normalizedCurrency,
            decimal.Round(markupPercent, 2, MidpointRounding.AwayFromZero),
            normalizedLanguage,
            joinedProviders));
    }

    public IReadOnlyList<string> GetEnabledProviderList() =>
        EnabledProviders
            .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
}

/// <summary>
/// Travel agency aggregate root (T54, T59).
/// </summary>
public sealed partial class Tenant : AggregateRoot<TenantId>
{
    public const int MaxNameLength = 200;
    public const int MaxSlugLength = 80;

    private Tenant()
    {
    }

    private Tenant(
        TenantId id,
        string name,
        string slug,
        TenantPlan plan,
        TenantSettings settings,
        DateTimeOffset createdAtUtc)
        : base(id)
    {
        Name = name;
        Slug = slug;
        Status = TenantStatus.Active;
        Plan = plan;
        Settings = settings;
        CreatedAtUtc = createdAtUtc;
    }

    public string Name { get; private set; } = string.Empty;

    public string Slug { get; private set; } = string.Empty;

    public TenantStatus Status { get; private set; }

    public TenantPlan Plan { get; private set; }

    public TenantSettings Settings { get; private set; } = TenantSettings.Default();

    public DateTimeOffset CreatedAtUtc { get; private set; }

    public static Result<Tenant> Create(
        string name,
        string slug,
        TenantPlan plan,
        DateTimeOffset nowUtc,
        TenantId? id = null)
    {
        string trimmedName = (name ?? string.Empty).Trim();
        if (string.IsNullOrWhiteSpace(trimmedName) || trimmedName.Length > MaxNameLength)
        {
            return Result<Tenant>.Failure(Error.Validation(
                "Tenant.InvalidName",
                nameof(Name),
                $"Tenant name is required and cannot exceed {MaxNameLength} characters."));
        }

        string normalizedSlug = (slug ?? string.Empty).Trim().ToLowerInvariant();
        if (string.IsNullOrWhiteSpace(normalizedSlug) ||
            normalizedSlug.Length > MaxSlugLength ||
            !SlugRegex().IsMatch(normalizedSlug))
        {
            return Result<Tenant>.Failure(Error.Validation(
                "Tenant.InvalidSlug",
                nameof(Slug),
                "Tenant slug must be lowercase alphanumeric with hyphens (e.g., nile-travel)."));
        }

        TenantId tenantId = id ?? TenantId.New();
        Tenant tenant = new(
            tenantId,
            trimmedName,
            normalizedSlug,
            plan,
            TenantSettings.Default(),
            nowUtc);

        tenant.RaiseDomainEvent(new TenantCreatedDomainEvent(
            Guid.CreateVersion7(),
            tenant.Id,
            tenant.Name,
            tenant.Slug,
            tenant.Plan.ToString(),
            nowUtc));

        return Result<Tenant>.Success(tenant);
    }

    public Result UpdateSettings(
        string currency,
        decimal markupPercent,
        string language,
        IReadOnlyCollection<string> enabledProviders,
        DateTimeOffset nowUtc)
    {
        Result<TenantSettings> settingsResult = TenantSettings.Create(
            currency,
            markupPercent,
            language,
            enabledProviders);

        if (settingsResult.IsFailure)
        {
            return Result.Failure(settingsResult.Error!);
        }

        Settings = settingsResult.Value!;
        RaiseDomainEvent(new TenantSettingsUpdatedDomainEvent(
            Guid.CreateVersion7(),
            Id,
            Settings.Currency,
            Settings.MarkupPercent,
            nowUtc));

        return Result.Success();
    }

    [GeneratedRegex("^[a-z0-9]+(?:-[a-z0-9]+)*$")]
    private static partial Regex SlugRegex();
}

/// <summary>
/// Tracks users invited into a tenant agency (T55).
/// </summary>
public sealed class TenantMembership : Entity<TenantMembershipId>, ITenantOwned
{
    public const int MaxEmailLength = 254;
    public const int MaxRoleLength = 50;
    public const int MaxKeycloakUserIdLength = 100;

    private TenantMembership()
    {
    }

    private TenantMembership(
        TenantMembershipId id,
        Guid tenantId,
        string keycloakUserId,
        string email,
        string role,
        DateTimeOffset invitedAtUtc)
        : base(id)
    {
        TenantId = tenantId;
        KeycloakUserId = keycloakUserId;
        Email = email;
        Role = role;
        Status = "Invited";
        InvitedAtUtc = invitedAtUtc;
    }

    public Guid TenantId { get; private set; }

    public string KeycloakUserId { get; private set; } = string.Empty;

    public string Email { get; private set; } = string.Empty;

    public string Role { get; private set; } = string.Empty;

    public string Status { get; private set; } = "Invited";

    public DateTimeOffset InvitedAtUtc { get; private set; }

    public void AssignTenant(Guid tenantId)
    {
        if (tenantId == Guid.Empty)
        {
            throw new ArgumentException("TenantId cannot be empty.", nameof(tenantId));
        }

        TenantId = tenantId;
    }

    public static Result<TenantMembership> Create(
        Guid tenantId,
        string keycloakUserId,
        string email,
        string role,
        DateTimeOffset invitedAtUtc)
    {
        if (tenantId == Guid.Empty)
        {
            return Result<TenantMembership>.Failure(Error.Validation(
                "TenantMembership.InvalidTenantId",
                nameof(TenantId),
                "TenantId is required."));
        }

        string normalizedEmail = (email ?? string.Empty).Trim().ToLowerInvariant();
        if (string.IsNullOrWhiteSpace(normalizedEmail) || !normalizedEmail.Contains('@'))
        {
            return Result<TenantMembership>.Failure(Error.Validation(
                "TenantMembership.InvalidEmail",
                nameof(Email),
                "A valid email address is required."));
        }

        string normalizedRole = (role ?? string.Empty).Trim().ToLowerInvariant();
        if (normalizedRole is not ("agent" or "tenant-admin"))
        {
            return Result<TenantMembership>.Failure(Error.Validation(
                "TenantMembership.InvalidRole",
                nameof(Role),
                "Invited members must have role 'agent' or 'tenant-admin'."));
        }

        return Result<TenantMembership>.Success(new TenantMembership(
            TenantMembershipId.New(),
            tenantId,
            keycloakUserId.Trim(),
            normalizedEmail,
            normalizedRole,
            invitedAtUtc));
    }
}
