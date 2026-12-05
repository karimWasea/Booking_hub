using BookingHub.BuildingBlocks.Domain.Primitives;
using BookingHub.BuildingBlocks.Web.Endpoints;
using BookingHub.BuildingBlocks.Web.Extensions;
using BookingHub.Modules.Search.Application.Features.SearchHotels;
using BookingHub.Modules.Search.Contracts.Dtos;
using Mediator;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

namespace BookingHub.Modules.Search.Api.Endpoints;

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
            .WithTags("Search")
            .WithSummary("Search available hotels")
            .WithDescription("Searches the Search module's denormalized listings by city, stay dates, and guest capacity.")
            .AllowAnonymous()
            .Produces<PagedResponse<HotelSearchItemResponse>>()
            .ProducesValidationProblem();
    }
}
