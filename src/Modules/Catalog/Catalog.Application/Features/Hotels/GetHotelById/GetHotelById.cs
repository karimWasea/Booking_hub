using BookingHub.BuildingBlocks.Application.Common.Caching;
using BookingHub.BuildingBlocks.Domain.Primitives;
using BookingHub.Modules.Catalog.Application.Abstractions;
using BookingHub.Modules.Catalog.Contracts.Dtos;
using FluentValidation;
using Mediator;

namespace BookingHub.Modules.Catalog.Application.Features.Hotels.GetHotelById;

public sealed record GetHotelByIdQuery(Guid HotelId)
    : IQuery<Result<HotelResponse>>, ICacheableQuery
{
    public string CacheKey => HotelCacheKeys.For(HotelId);

    public TimeSpan? Expiration => TimeSpan.FromMinutes(5);

    public IReadOnlyCollection<string>? Tags => ["catalog:hotels"];
}

public sealed class GetHotelByIdQueryValidator : AbstractValidator<GetHotelByIdQuery>
{
    public GetHotelByIdQueryValidator()
    {
        RuleFor(x => x.HotelId).NotEmpty();
    }
}

public sealed class GetHotelByIdQueryHandler(IHotelReadRepository hotels)
    : IQueryHandler<GetHotelByIdQuery, Result<HotelResponse>>
{
    public async ValueTask<Result<HotelResponse>> Handle(
        GetHotelByIdQuery query,
        CancellationToken cancellationToken)
    {
        HotelResponse? hotel = await hotels.GetByIdAsync(query.HotelId, cancellationToken);
        return hotel is null
            ? Result<HotelResponse>.Failure(Error.NotFound(
                "Hotel.NotFound",
                "Hotel not found",
                $"Hotel '{query.HotelId}' was not found."))
            : Result<HotelResponse>.Success(hotel);
    }
}
