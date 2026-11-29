using BookingHub.Application.Dtos;
using BookingHub.Domain.Primitives;
using Mediator;

namespace BookingHub.Application.Features.Hotels.SearchHotels;

public sealed record SearchHotelsQuery(
    string? City,
    DateOnly? CheckIn,
    DateOnly? CheckOut,
    int? Guests,
    int? Page,
    int? PageSize) : IQuery<Result<PagedResponse<HotelSearchItemResponse>>>;
