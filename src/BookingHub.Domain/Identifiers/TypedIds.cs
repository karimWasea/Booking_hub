namespace BookingHub.Domain.Identifiers;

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

public readonly record struct BookingId(Guid Value) : IComparable<BookingId>
{
    public static BookingId Empty => new(Guid.Empty);

    public static BookingId New() => new(Guid.CreateVersion7());

    public static BookingId From(Guid value) => new(value);

    public int CompareTo(BookingId other) => Value.CompareTo(other.Value);

    public override string ToString() => Value.ToString();
}

public readonly record struct RoomInventoryId(Guid Value) : IComparable<RoomInventoryId>
{
    public static RoomInventoryId Empty => new(Guid.Empty);

    public static RoomInventoryId New() => new(Guid.CreateVersion7());

    public static RoomInventoryId From(Guid value) => new(value);

    public int CompareTo(RoomInventoryId other) => Value.CompareTo(other.Value);

    public override string ToString() => Value.ToString();
}
