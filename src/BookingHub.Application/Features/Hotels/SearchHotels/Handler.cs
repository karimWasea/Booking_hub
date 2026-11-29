using BookingHub.Application.Abstractions.Read;
using BookingHub.Application.Dtos;
using BookingHub.Domain.Primitives;
using BookingHub.Domain.ValueObjects;
using Mediator;

namespace BookingHub.Application.Features.Hotels.SearchHotels;

public sealed class SearchHotelsQueryHandler(IHotelReadRepository hotels)
    : IQueryHandler<SearchHotelsQuery, Result<PagedResponse<HotelSearchItemResponse>>>
{
    public async ValueTask<Result<PagedResponse<HotelSearchItemResponse>>> Handle(
        SearchHotelsQuery query,
        CancellationToken cancellationToken)
    {
        int page = query.Page ?? 1;
        int pageSize = query.PageSize ?? 10;

        if (query.CheckIn.HasValue && query.CheckOut.HasValue)
        {
            Result<DateRange> stayResult = DateRange.Create(query.CheckIn.Value, query.CheckOut.Value);
            if (stayResult.IsFailure)
            {
                return Result<PagedResponse<HotelSearchItemResponse>>.Success(
                    new PagedResponse<HotelSearchItemResponse>([], page, pageSize, 0, 0));
            }
        }

        PagedResponse<HotelSearchItemResponse> result = await hotels.SearchAsync(
            new SearchHotelsRequest
            {
                City = query.City,
                CheckIn = query.CheckIn,
                CheckOut = query.CheckOut,
                Guests = query.Guests,
                Page = query.Page,
                PageSize = query.PageSize
            },
            cancellationToken);

        return Result<PagedResponse<HotelSearchItemResponse>>.Success(result);
    }
}
