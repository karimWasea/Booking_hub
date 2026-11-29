using BookingHub.Domain.Primitives;
using Mediator;

namespace BookingHub.Application.Features.Hotels.UpdateHotel;

public sealed record UpdateHotelCommand(
    Guid HotelId,
    string Name,
    string City,
    string Address,
    int Stars,
    string? Description) : ICommand<Result<Guid>>;
