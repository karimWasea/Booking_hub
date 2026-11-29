using BookingHub.Api.Endpoints;
using BookingHub.Api.Extensions;
using BookingHub.Application.Dtos;
using BookingHub.Application.Features.Hotels.GetAllHotels;
using BookingHub.Domain.Primitives;
using Mediator;

namespace BookingHub.Api.Features.Hotels.GetAllHotels;

internal sealed class GetAllHotelsEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapGet("/hotels", async (
                ISender sender,
                CancellationToken cancellationToken) =>
            {
                Result<IReadOnlyList<HotelResponse>> result = await sender.Send(
                    new GetAllHotelsQuery(),
                    cancellationToken);

                return result.IsSuccess
                    ? Results.Ok(result.Value)
                    : result.Error!.ToHttpResult();
            })
            .WithTags("Hotels")
            .WithSummary("List hotels")
            .WithDescription("Returns every hotel ordered by name.")
            .Produces<IReadOnlyList<HotelResponse>>();
    }
}
