namespace BookingHub.Modules.Catalog.Contracts.Dtos;

public abstract record HotelMutationRequest
{
    public required string Name { get; init; }
    public required string City { get; init; }
    public required string Address { get; init; }
    public int Stars { get; init; }
    public string? Description { get; init; }
}

public sealed record CreateHotelRequest : HotelMutationRequest;

public sealed record UpdateHotelRequest : HotelMutationRequest;

public sealed record HotelResponse(
    Guid Id,
    string Name,
    string City,
    string Address,
    int Stars,
    string? Description);

public sealed record CreateRoomTypeRequest
{
    public required string Name { get; init; }
    public int Capacity { get; init; }
    public decimal PricePerNight { get; init; }
    public int Count { get; init; }
}

public sealed record ChangeRoomTypePriceRequest
{
    public decimal PricePerNight { get; init; }
}

public sealed record RoomTypeResponse(
    Guid Id,
    Guid HotelId,
    string Name,
    int Capacity,
    decimal PricePerNight,
    int Count,
    string Currency = "USD");
