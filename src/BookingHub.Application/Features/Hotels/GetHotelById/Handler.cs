using BookingHub.Application.Abstractions.Read;
using BookingHub.Application.Dtos;
using BookingHub.Domain.Primitives;
using Mediator;

namespace BookingHub.Application.Features.Hotels.GetHotelById;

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
