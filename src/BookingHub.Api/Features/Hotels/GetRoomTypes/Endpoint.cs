using BookingHub.Api.Endpoints;
using BookingHub.Api.Extensions;
using BookingHub.Application.Dtos;
using BookingHub.Application.Features.Hotels.GetRoomTypes;
using BookingHub.Domain.Primitives;
using Mediator;

namespace BookingHub.Api.Features.Hotels.GetRoomTypes;

internal sealed class GetRoomTypesEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapGet("/hotels/{id:guid}/room-types", async (
                Guid id,
                ISender sender,
                CancellationToken cancellationToken) =>
            {
                Result<IReadOnlyList<RoomTypeResponse>> result = await sender.Send(
                    new GetRoomTypesQuery(id),
                    cancellationToken);

                return result.IsSuccess
                    ? Results.Ok(result.Value)
                    : result.Error!.ToHttpResult();
            })
            .WithTags("Hotels")
            .WithSummary("List a hotel's room types")
            .WithDescription("Returns the room types for one hotel ordered by price.")
            .Produces<IReadOnlyList<RoomTypeResponse>>()
            .ProducesProblem(StatusCodes.Status404NotFound);
    }
}
