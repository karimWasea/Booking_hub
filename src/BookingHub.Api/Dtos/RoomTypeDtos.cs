using System.ComponentModel.DataAnnotations;
using System.Linq.Expressions;
using BookingHub.Api.Entities;

namespace BookingHub.Api.Dtos;

public sealed record CreateRoomTypeRequest
{
    [Required]
    [StringLength(100, MinimumLength = 1)]
    public required string Name { get; init; }

    [Range(1, 20)]
    public int Capacity { get; init; }

    [Range(typeof(decimal), "0.01", "1000000")]
    public decimal PricePerNight { get; init; }

    [Range(1, 10000)]
    public int Count { get; init; }
}

public sealed record RoomTypeResponse(
    Guid Id,
    Guid HotelId,
    string Name,
    int Capacity,
    decimal PricePerNight,
    int Count);

internal static class RoomTypeMappings
{
    public static Expression<Func<RoomType, RoomTypeResponse>> ToResponseExpression { get; } =
        roomType => new RoomTypeResponse(
            roomType.Id,
            roomType.HotelId,
            roomType.Name,
            roomType.Capacity,
            roomType.PricePerNight,
            roomType.Count);

    public static RoomTypeResponse ToResponse(this RoomType roomType) =>
        new(
            roomType.Id,
            roomType.HotelId,
            roomType.Name,
            roomType.Capacity,
            roomType.PricePerNight,
            roomType.Count);

    public static RoomType ToEntity(this CreateRoomTypeRequest request, Guid hotelId) =>
        new()
        {
            Id = Guid.CreateVersion7(),
            HotelId = hotelId,
            Name = request.Name.Trim(),
            Capacity = request.Capacity,
            PricePerNight = request.PricePerNight,
            Count = request.Count
        };
}
