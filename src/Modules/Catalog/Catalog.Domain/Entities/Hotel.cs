using BookingHub.BuildingBlocks.Domain.Primitives;
using BookingHub.Modules.Catalog.Domain.Events;
using BookingHub.Modules.Catalog.Domain.Identifiers;
using BookingHub.Modules.Catalog.Domain.ValueObjects;

namespace BookingHub.Modules.Catalog.Domain.Entities;

public sealed class Hotel : AggregateRoot<HotelId>
{
    public const int MaxNameLength = 200;
    public const int MinStars = 1;
    public const int MaxStars = 5;
    public const int MaxDescriptionLength = 2000;

    private readonly List<RoomType> _roomTypes = [];

    private Hotel()
    {
    }

    private Hotel(
        HotelId id,
        string name,
        Address address,
        int stars,
        string? description)
        : base(id)
    {
        Name = name;
        Address = address;
        Stars = stars;
        Description = description;
    }

    public string Name { get; private set; } = string.Empty;

    public Address Address { get; private set; } = null!;

    public int Stars { get; private set; }

    public string? Description { get; private set; }

    public IReadOnlyCollection<RoomType> RoomTypes => _roomTypes.AsReadOnly();

    public static Result<Hotel> Create(
        string name,
        Address address,
        int stars,
        string? description = null,
        HotelId? id = null,
        DateTimeOffset? nowUtc = null)
    {
        if (id.HasValue && id.Value == HotelId.Empty)
        {
            return Result<Hotel>.Failure(Error.Validation(
                "Hotel.EmptyId",
                nameof(Id),
                "Hotel ID cannot be empty."));
        }

        Result<string> nameResult = ValidateName(name);
        if (nameResult.IsFailure)
        {
            return Result<Hotel>.Failure(nameResult.Error!);
        }

        if (address is null)
        {
            return Result<Hotel>.Failure(Error.Validation(
                "Hotel.MissingAddress",
                nameof(Address),
                "Hotel address is required."));
        }

        Result starsResult = ValidateStars(stars);
        if (starsResult.IsFailure)
        {
            return Result<Hotel>.Failure(starsResult.Error!);
        }

        Result<string?> descriptionResult = ValidateDescription(description);
        if (descriptionResult.IsFailure)
        {
            return Result<Hotel>.Failure(descriptionResult.Error!);
        }

        HotelId hotelId = id ?? HotelId.New();
        DateTimeOffset occurredAt = nowUtc ?? DateTimeOffset.UtcNow;

        Hotel hotel = new(
            hotelId,
            nameResult.Value!,
            address,
            stars,
            descriptionResult.Value);

        hotel.RaiseDomainEvent(new HotelCreatedDomainEvent(
            Guid.CreateVersion7(),
            occurredAt,
            hotel.Id,
            hotel.Name,
            hotel.Address.City,
            hotel.Address.Street,
            hotel.Stars,
            hotel.Description));

        return Result<Hotel>.Success(hotel);
    }

    public Result Rename(string newName, DateTimeOffset? nowUtc = null)
    {
        Result<string> nameResult = ValidateName(newName);
        if (nameResult.IsFailure)
        {
            return Result.Failure(nameResult.Error!);
        }

        Name = nameResult.Value!;

        RaiseDomainEvent(new HotelUpdatedDomainEvent(
            Guid.CreateVersion7(),
            nowUtc ?? DateTimeOffset.UtcNow,
            Id,
            Name,
            Address.City,
            Address.Street,
            Stars,
            Description));

        return Result.Success();
    }

    public Result UpdateDetails(
        string name,
        Address address,
        int stars,
        string? description,
        DateTimeOffset? nowUtc = null)
    {
        Result<string> nameResult = ValidateName(name);
        if (nameResult.IsFailure)
        {
            return Result.Failure(nameResult.Error!);
        }

        if (address is null)
        {
            return Result.Failure(Error.Validation(
                "Hotel.MissingAddress",
                nameof(Address),
                "Hotel address is required."));
        }

        Result starsResult = ValidateStars(stars);
        if (starsResult.IsFailure)
        {
            return Result.Failure(starsResult.Error!);
        }

        Result<string?> descriptionResult = ValidateDescription(description);
        if (descriptionResult.IsFailure)
        {
            return Result.Failure(descriptionResult.Error!);
        }

        Name = nameResult.Value!;
        Address = address;
        Stars = stars;
        Description = descriptionResult.Value;

        RaiseDomainEvent(new HotelUpdatedDomainEvent(
            Guid.CreateVersion7(),
            nowUtc ?? DateTimeOffset.UtcNow,
            Id,
            Name,
            Address.City,
            Address.Street,
            Stars,
            Description));

        return Result.Success();
    }

    public void MarkDeleted(DateTimeOffset? nowUtc = null)
    {
        RaiseDomainEvent(new HotelDeletedDomainEvent(
            Guid.CreateVersion7(),
            nowUtc ?? DateTimeOffset.UtcNow,
            Id));
    }

    public Result<RoomType> AddRoomType(
        string name,
        int capacity,
        Money pricePerNight,
        int count,
        RoomTypeId? id = null,
        DateTimeOffset? nowUtc = null)
    {
        Result<RoomType> roomTypeResult = RoomType.Create(
            Id,
            name,
            capacity,
            pricePerNight,
            count,
            id);

        if (roomTypeResult.IsFailure)
        {
            return roomTypeResult;
        }

        RoomType roomType = roomTypeResult.Value!;

        if (_roomTypes.Any(existing =>
            string.Equals(existing.Name, roomType.Name, StringComparison.OrdinalIgnoreCase)))
        {
            return Result<RoomType>.Failure(Error.Conflict(
                "Hotel.DuplicateRoomType",
                "Duplicate room type",
                $"A room type named '{roomType.Name}' already exists for this hotel."));
        }

        roomType.AttachHotel(this);
        _roomTypes.Add(roomType);

        RaiseDomainEvent(new RoomTypeAddedDomainEvent(
            Guid.CreateVersion7(),
            nowUtc ?? DateTimeOffset.UtcNow,
            Id,
            roomType.Id,
            roomType.Name,
            roomType.Capacity,
            roomType.PricePerNight,
            roomType.Count));

        return Result<RoomType>.Success(roomType);
    }

    public Result<RoomType> ChangeRoomTypePrice(
        RoomTypeId roomTypeId,
        Money newPrice,
        DateTimeOffset? nowUtc = null)
    {
        RoomType? roomType = _roomTypes.FirstOrDefault(rt => rt.Id == roomTypeId);
        if (roomType is null)
        {
            return Result<RoomType>.Failure(Error.NotFound(
                "RoomType.NotFound",
                "Room type not found",
                $"Room type '{roomTypeId}' was not found for hotel '{Id}'."));
        }

        Money oldPrice = roomType.PricePerNight;
        Result priceResult = roomType.ChangePrice(newPrice);
        if (priceResult.IsFailure)
        {
            return Result<RoomType>.Failure(priceResult.Error!);
        }

        RaiseDomainEvent(new RoomTypePriceChangedDomainEvent(
            Guid.CreateVersion7(),
            nowUtc ?? DateTimeOffset.UtcNow,
            Id,
            roomType.Id,
            oldPrice,
            roomType.PricePerNight));

        return Result<RoomType>.Success(roomType);
    }

    private static Result<string> ValidateName(string name)
    {
        string normalized = name?.Trim() ?? string.Empty;
        if (normalized.Length == 0)
        {
            return Result<string>.Failure(Error.Validation(
                "Hotel.EmptyName",
                nameof(Name),
                "Hotel name is required."));
        }

        if (normalized.Length > MaxNameLength)
        {
            return Result<string>.Failure(Error.Validation(
                "Hotel.NameTooLong",
                nameof(Name),
                $"Hotel name cannot exceed {MaxNameLength} characters."));
        }

        return Result<string>.Success(normalized);
    }

    private static Result ValidateStars(int stars)
    {
        if (stars is < MinStars or > MaxStars)
        {
            return Result.Failure(Error.Validation(
                "Hotel.InvalidStars",
                nameof(Stars),
                $"Star rating must be between {MinStars} and {MaxStars}."));
        }

        return Result.Success();
    }

    private static Result<string?> ValidateDescription(string? description)
    {
        if (string.IsNullOrWhiteSpace(description))
        {
            return Result<string?>.Success(null);
        }

        string normalized = description.Trim();
        if (normalized.Length > MaxDescriptionLength)
        {
            return Result<string?>.Failure(Error.Validation(
                "Hotel.DescriptionTooLong",
                nameof(Description),
                $"Description cannot exceed {MaxDescriptionLength} characters."));
        }

        return Result<string?>.Success(normalized);
    }
}
