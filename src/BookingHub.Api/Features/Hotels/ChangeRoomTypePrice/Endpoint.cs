using BookingHub.Api.Endpoints;
using BookingHub.Api.Extensions;
using BookingHub.Application.Dtos;
using BookingHub.Application.Features.Hotels.ChangeRoomTypePrice;
using BookingHub.Application.Features.Hotels.GetRoomTypes;
using BookingHub.Domain.Primitives;
using Mediator;

namespace BookingHub.Api.Features.Hotels.ChangeRoomTypePrice;

internal sealed class ChangeRoomTypePriceEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPatch("/hotels/{id:guid}/room-types/{roomTypeId:guid}/price", async (
                Guid id,
                Guid roomTypeId,
                ChangeRoomTypePriceRequest request,
                ISender sender,
                CancellationToken cancellationToken) =>
            {
                Result<Guid> changed = await sender.Send(
                    new ChangeRoomTypePriceCommand(id, roomTypeId, request.PricePerNight),
                    cancellationToken);

                if (changed.IsFailure)
                {
                    return changed.Error!.ToHttpResult();
                }

                Result<IReadOnlyList<RoomTypeResponse>> roomTypes = await sender.Send(
                    new GetRoomTypesQuery(id),
                    cancellationToken);

                if (roomTypes.IsFailure)
                {
                    return roomTypes.Error!.ToHttpResult();
                }

                RoomTypeResponse? roomType = roomTypes.Value!
                    .FirstOrDefault(candidate => candidate.Id == changed.Value);

                return roomType is null
                    ? Results.Problem(
                        title: "Room type not found",
                        detail: $"Room type '{changed.Value}' was updated but could not be read back.",
                        statusCode: StatusCodes.Status500InternalServerError)
                    : Results.Ok(roomType);
            })
            .WithTags("Hotels")
            .WithSummary("Change a room type's price")
            .WithDescription("Updates the nightly price for one room type and returns the updated room type.")
            .Produces<RoomTypeResponse>()
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status404NotFound);
    }
}
