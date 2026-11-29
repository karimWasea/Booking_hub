using BookingHub.Domain.Primitives;
using Mediator;

namespace BookingHub.Application.Features.Hotels.ChangeRoomTypePrice;

public sealed record ChangeRoomTypePriceCommand(
    Guid HotelId,
    Guid RoomTypeId,
    decimal PricePerNight) : ICommand<Result<Guid>>;
