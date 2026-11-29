using BookingHub.Domain.Primitives;
using Mediator;

namespace BookingHub.Application.Features.Hotels.CreateHotel;

public sealed record CreateHotelCommand(
    string Name,
    string City,
    string Address,
    int Stars,
    string? Description) : ICommand<Result<Guid>>;
