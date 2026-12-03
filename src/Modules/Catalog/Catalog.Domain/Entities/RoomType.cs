using BookingHub.BuildingBlocks.Domain.Primitives;
using BookingHub.Modules.Catalog.Domain.Identifiers;
using BookingHub.Modules.Catalog.Domain.ValueObjects;

namespace BookingHub.Modules.Catalog.Domain.Entities;

public sealed class RoomType : Entity<RoomTypeId>
{
    public const int MaxNameLength = 100;
    public const int MinCapacity = 1;
    public const int MaxCapacity = 20;
    public const int MinCount = 1;
    public const int MaxCount = 10_000;

    private RoomType()
    {
    }

    private RoomType(
        RoomTypeId id,
        HotelId hotelId,
        string name,
        int capacity,
        Money pricePerNight,
        int count)
        : base(id)
    {
        HotelId = hotelId;
        Name = name;
        Capacity = capacity;
        PricePerNight = pricePerNight;
        Count = count;
    }

    public HotelId HotelId { get; private set; }

    public string Name { get; private set; } = string.Empty;

    public int Capacity { get; private set; }

    public Money PricePerNight { get; private set; } = null!;

    public int Count { get; private set; }

    public Hotel Hotel { get; private set; } = null!;

    internal static Result<RoomType> Create(
        HotelId hotelId,
        string name,
        int capacity,
        Money pricePerNight,
        int count,
        RoomTypeId? id = null)
    {
        if (hotelId == HotelId.Empty)
        {
            return Result<RoomType>.Failure(Error.Validation(
                "RoomType.EmptyHotelId",
                nameof(HotelId),
                "Hotel ID is required."));
        }

        if (id.HasValue && id.Value == RoomTypeId.Empty)
        {
            return Result<RoomType>.Failure(Error.Validation(
                "RoomType.EmptyId",
                nameof(Id),
                "Room type ID cannot be empty."));
        }

        string normalizedName = name?.Trim() ?? string.Empty;
        if (normalizedName.Length == 0)
        {
            return Result<RoomType>.Failure(Error.Validation(
                "RoomType.EmptyName",
                nameof(Name),
                "Room type name is required."));
        }

        if (normalizedName.Length > MaxNameLength)
        {
            return Result<RoomType>.Failure(Error.Validation(
                "RoomType.NameTooLong",
                nameof(Name),
                $"Room type name cannot exceed {MaxNameLength} characters."));
        }

        if (capacity is < MinCapacity or > MaxCapacity)
        {
            return Result<RoomType>.Failure(Error.Validation(
                "RoomType.InvalidCapacity",
                nameof(Capacity),
                $"Capacity must be between {MinCapacity} and {MaxCapacity}."));
        }

        if (pricePerNight is null || pricePerNight.Amount <= 0m)
        {
            return Result<RoomType>.Failure(Error.Validation(
                "RoomType.InvalidPrice",
                nameof(PricePerNight),
                "Price per night must be greater than zero."));
        }

        if (count is < MinCount or > MaxCount)
        {
            return Result<RoomType>.Failure(Error.Validation(
                "RoomType.InvalidCount",
                nameof(Count),
                $"Room count must be between {MinCount} and {MaxCount}."));
        }

        RoomTypeId roomTypeId = id ?? RoomTypeId.New();
        return Result<RoomType>.Success(new RoomType(
            roomTypeId,
            hotelId,
            normalizedName,
            capacity,
            pricePerNight,
            count));
    }

    internal Result ChangePrice(Money newPrice)
    {
        if (newPrice is null || newPrice.Amount <= 0m)
        {
            return Result.Failure(Error.Validation(
                "RoomType.InvalidPrice",
                nameof(PricePerNight),
                "Price per night must be greater than zero."));
        }

        PricePerNight = newPrice;
        return Result.Success();
    }

    internal void AttachHotel(Hotel hotel)
    {
        Hotel = hotel;
    }
}
