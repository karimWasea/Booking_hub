using BookingHub.Application.Common.Caching;
using BookingHub.Application.Dtos;
using BookingHub.Domain.Primitives;
using Mediator;

namespace BookingHub.Application.Features.Hotels.GetHotelById;

public sealed record GetHotelByIdQuery(Guid HotelId)
    : IQuery<Result<HotelResponse>>, ICacheableQuery
{
    public string CacheKey => HotelCacheKeys.For(HotelId);

    public TimeSpan? Expiration => TimeSpan.FromMinutes(5);
}
