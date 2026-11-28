using BookingHub.Domain.Entities;

namespace BookingHub.Application.Dtos;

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

public static class HotelMappings
{
    public static HotelResponse ToResponse(this Hotel hotel) =>
        new(
            hotel.Id.Value,
            hotel.Name,
            hotel.Address.City,
            hotel.Address.Street,
            hotel.Stars,
            hotel.Description);
}
