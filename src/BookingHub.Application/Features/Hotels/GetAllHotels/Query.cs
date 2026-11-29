using BookingHub.Application.Dtos;
using BookingHub.Domain.Primitives;
using Mediator;

namespace BookingHub.Application.Features.Hotels.GetAllHotels;

public sealed record GetAllHotelsQuery : IQuery<Result<IReadOnlyList<HotelResponse>>>;
