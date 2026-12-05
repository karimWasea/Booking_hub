namespace BookingHub.Modules.Tenants.Domain.Identifiers;

public readonly record struct TenantId(Guid Value) : IComparable<TenantId>
{
    public static TenantId Empty => new(Guid.Empty);

    public static TenantId New() => new(Guid.CreateVersion7());

    public static TenantId From(Guid value) => new(value);

    public int CompareTo(TenantId other) => Value.CompareTo(other.Value);

    public override string ToString() => Value.ToString();
}

public readonly record struct TenantMembershipId(Guid Value) : IComparable<TenantMembershipId>
{
    public static TenantMembershipId Empty => new(Guid.Empty);

    public static TenantMembershipId New() => new(Guid.CreateVersion7());

    public static TenantMembershipId From(Guid value) => new(value);

    public int CompareTo(TenantMembershipId other) => Value.CompareTo(other.Value);

    public override string ToString() => Value.ToString();
}
