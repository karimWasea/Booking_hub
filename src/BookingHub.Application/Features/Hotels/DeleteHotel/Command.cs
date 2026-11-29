using BookingHub.Domain.Primitives;
using Mediator;

namespace BookingHub.Application.Features.Hotels.DeleteHotel;

public sealed record DeleteHotelCommand(Guid HotelId) : ICommand<Result>;
