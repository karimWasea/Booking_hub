namespace BookingHub.Modules.Booking.Domain.Identifiers;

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

public readonly record struct HotelRefId(Guid Value) : IComparable<HotelRefId>
{
    public static HotelRefId Empty => new(Guid.Empty);

    public static HotelRefId From(Guid value) => new(value);

    public int CompareTo(HotelRefId other) => Value.CompareTo(other.Value);

    public override string ToString() => Value.ToString();
}

public readonly record struct RoomTypeRefId(Guid Value) : IComparable<RoomTypeRefId>
{
    public static RoomTypeRefId Empty => new(Guid.Empty);

    public static RoomTypeRefId From(Guid value) => new(value);

    public int CompareTo(RoomTypeRefId other) => Value.CompareTo(other.Value);

    public override string ToString() => Value.ToString();
}
