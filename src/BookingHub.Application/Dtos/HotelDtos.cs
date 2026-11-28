using System.Linq.Expressions;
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
    public static Expression<Func<Hotel, HotelResponse>> ToResponseExpression { get; } =
        hotel => new HotelResponse(
            hotel.Id,
            hotel.Name,
            hotel.City,
            hotel.Address,
            hotel.Stars,
            hotel.Description);

    public static HotelResponse ToResponse(this Hotel hotel) =>
        new(
            hotel.Id,
            hotel.Name,
            hotel.City,
            hotel.Address,
            hotel.Stars,
            hotel.Description);

    public static Hotel ToEntity(this CreateHotelRequest request)
    {
        (string name, string city, string address, int stars, string? description) = request.Normalize();
        return new Hotel
        {
            Id = Guid.CreateVersion7(),
            Name = name,
            City = city,
            Address = address,
            Stars = stars,
            Description = description
        };
    }

    public static void ApplyTo(this UpdateHotelRequest request, Hotel hotel)
    {
        (string name, string city, string address, int stars, string? description) = request.Normalize();
        hotel.Name = name;
        hotel.City = city;
        hotel.Address = address;
        hotel.Stars = stars;
        hotel.Description = description;
    }

    private static (string Name, string City, string Address, int Stars, string? Description) Normalize(
        this HotelMutationRequest request) =>
        (
            request.Name.Trim(),
            request.City.Trim(),
            request.Address.Trim(),
            request.Stars,
            string.IsNullOrWhiteSpace(request.Description) ? null : request.Description.Trim()
        );
}
