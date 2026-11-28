using BookingHub.Domain.Entities;

namespace BookingHub.Application.Dtos;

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

public static class RoomTypeMappings
{
    public static RoomTypeResponse ToResponse(this RoomType roomType) =>
        new(
            roomType.Id.Value,
            roomType.HotelId.Value,
            roomType.Name,
            roomType.Capacity,
            roomType.PricePerNight.Amount,
            roomType.Count,
            roomType.PricePerNight.Currency);
}
