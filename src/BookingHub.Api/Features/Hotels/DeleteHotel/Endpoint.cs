using BookingHub.Api.Endpoints;
using BookingHub.Api.Extensions;
using BookingHub.Application.Features.Hotels.DeleteHotel;
using BookingHub.Domain.Primitives;
using Mediator;

namespace BookingHub.Api.Features.Hotels.DeleteHotel;

internal sealed class DeleteHotelEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapDelete("/hotels/{id:guid}", async (
                Guid id,
                ISender sender,
                CancellationToken cancellationToken) =>
            {
                Result result = await sender.Send(
                    new DeleteHotelCommand(id),
                    cancellationToken);

                return result.IsSuccess
                    ? Results.NoContent()
                    : result.Error!.ToHttpResult();
            })
            .WithTags("Hotels")
            .WithSummary("Delete a hotel")
            .WithDescription("Deletes a hotel without bookings and removes the cached hotel entry.")
            .Produces(StatusCodes.Status204NoContent)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict);
    }
}
