namespace BookingHub.Modules.Catalog.Domain.Identifiers;

public readonly record struct HotelId(Guid Value) : IComparable<HotelId>
{
    public static HotelId Empty => new(Guid.Empty);

    public static HotelId New() => new(Guid.CreateVersion7());

    public static HotelId From(Guid value) => new(value);

    public int CompareTo(HotelId other) => Value.CompareTo(other.Value);

    public override string ToString() => Value.ToString();
}

public readonly record struct RoomTypeId(Guid Value) : IComparable<RoomTypeId>
{
    public static RoomTypeId Empty => new(Guid.Empty);

    public static RoomTypeId New() => new(Guid.CreateVersion7());

    public static RoomTypeId From(Guid value) => new(value);

    public int CompareTo(RoomTypeId other) => Value.CompareTo(other.Value);

    public override string ToString() => Value.ToString();
}
