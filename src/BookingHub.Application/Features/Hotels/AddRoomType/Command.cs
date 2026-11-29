using BookingHub.Domain.Primitives;
using Mediator;

namespace BookingHub.Application.Features.Hotels.AddRoomType;

public sealed record AddRoomTypeCommand(
    Guid HotelId,
    string Name,
    int Capacity,
    decimal PricePerNight,
    int Count) : ICommand<Result<Guid>>;
