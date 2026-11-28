using System.Linq.Expressions;
using BookingHub.Domain.Entities;

namespace BookingHub.Application.Dtos;

public sealed record CreateRoomTypeRequest
{
    public required string Name { get; init; }
    public int Capacity { get; init; }
    public decimal PricePerNight { get; init; }
    public int Count { get; init; }
}

public sealed record RoomTypeResponse(
    Guid Id,
    Guid HotelId,
    string Name,
    int Capacity,
    decimal PricePerNight,
    int Count);

public static class RoomTypeMappings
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
