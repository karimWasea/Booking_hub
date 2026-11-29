using BookingHub.Application.Dtos;
using BookingHub.Domain.Primitives;
using Mediator;

namespace BookingHub.Application.Features.Hotels.GetRoomTypes;

public sealed record GetRoomTypesQuery(Guid HotelId)
    : IQuery<Result<IReadOnlyList<RoomTypeResponse>>>;
