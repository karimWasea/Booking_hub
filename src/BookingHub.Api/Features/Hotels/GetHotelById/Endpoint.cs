using BookingHub.Api.Endpoints;
using BookingHub.Api.Extensions;
using BookingHub.Application.Dtos;
using BookingHub.Application.Features.Hotels.GetHotelById;
using BookingHub.Domain.Primitives;
using Mediator;

namespace BookingHub.Api.Features.Hotels.GetHotelById;

internal sealed class GetHotelByIdEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapGet("/hotels/{id:guid}", async (
                Guid id,
                ISender sender,
                CancellationToken cancellationToken) =>
            {
                Result<HotelResponse> result = await sender.Send(
                    new GetHotelByIdQuery(id),
                    cancellationToken);

                return result.IsSuccess
                    ? Results.Ok(result.Value)
                    : result.Error!.ToHttpResult();
            })
            .WithTags("Hotels")
            .WithSummary("Get a hotel by id")
            .WithDescription("Returns one hotel. Successful responses are cached in Redis and invalidated when the hotel changes.")
            .Produces<HotelResponse>()
            .ProducesProblem(StatusCodes.Status404NotFound);
    }
}
