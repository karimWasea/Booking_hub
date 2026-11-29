using BookingHub.Api.Endpoints;
using BookingHub.Api.Extensions;
using BookingHub.Application.Dtos;
using BookingHub.Application.Features.Hotels.SearchHotels;
using BookingHub.Domain.Primitives;
using Mediator;
using Microsoft.AspNetCore.Mvc;

namespace BookingHub.Api.Features.Hotels.SearchHotels;

internal sealed class SearchHotelsEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapGet("/hotels/search", async (
                [AsParameters] SearchHotelsRequest request,
                ISender sender,
                CancellationToken cancellationToken) =>
            {
                Result<PagedResponse<HotelSearchItemResponse>> result = await sender.Send(
                    new SearchHotelsQuery(
                        request.City,
                        request.CheckIn,
                        request.CheckOut,
                        request.Guests,
                        request.Page,
                        request.PageSize),
                    cancellationToken);

                return result.IsSuccess
                    ? Results.Ok(result.Value)
                    : result.Error!.ToHttpResult();
            })
            .WithTags("Hotels")
            .WithSummary("Search hotels")
            .WithDescription("Filters hotels by city, stay dates and guest capacity, then returns per-room availability and stay totals.")
            .Produces<PagedResponse<HotelSearchItemResponse>>()
            .ProducesValidationProblem();
    }
}
