namespace BookingHub.BuildingBlocks.Application.Abstractions.Security;

/// <summary>
/// Scoped ambient context holding the resolved tenant and caller identity for the current request (T56).
/// </summary>
public interface ITenantContext
{
    Guid? TenantId { get; }

    bool HasTenant { get; }

    bool IsPlatformAdmin { get; }

    string? UserId { get; }

    void Set(Guid? tenantId, bool isPlatformAdmin, string? userId = null);
}

public sealed class TenantContext : ITenantContext
{
    public Guid? TenantId { get; private set; }

    public bool HasTenant => TenantId.HasValue && TenantId.Value != Guid.Empty;

    public bool IsPlatformAdmin { get; private set; }

    public string? UserId { get; private set; }

    public void Set(Guid? tenantId, bool isPlatformAdmin, string? userId = null)
    {
        TenantId = tenantId is { } id && id != Guid.Empty ? id : null;
        IsPlatformAdmin = isPlatformAdmin;
        UserId = string.IsNullOrWhiteSpace(userId) ? null : userId.Trim();
    }
}
