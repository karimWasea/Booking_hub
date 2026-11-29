using BookingHub.Api.Endpoints;
using BookingHub.Api.Extensions;
using BookingHub.Application.Dtos;
using BookingHub.Application.Features.Hotels.AddRoomType;
using BookingHub.Application.Features.Hotels.GetRoomTypes;
using BookingHub.Domain.Primitives;
using Mediator;

namespace BookingHub.Api.Features.Hotels.AddRoomType;

internal sealed class AddRoomTypeEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPost("/hotels/{id:guid}/room-types", async (
                Guid id,
                CreateRoomTypeRequest request,
                ISender sender,
                CancellationToken cancellationToken) =>
            {
                Result<Guid> created = await sender.Send(
                    new AddRoomTypeCommand(
                        id,
                        request.Name,
                        request.Capacity,
                        request.PricePerNight,
                        request.Count),
                    cancellationToken);

                if (created.IsFailure)
                {
                    return created.Error!.ToHttpResult();
                }

                Result<IReadOnlyList<RoomTypeResponse>> roomTypes = await sender.Send(
                    new GetRoomTypesQuery(id),
                    cancellationToken);

                if (roomTypes.IsFailure)
                {
                    return roomTypes.Error!.ToHttpResult();
                }

                RoomTypeResponse? roomType = roomTypes.Value!
                    .FirstOrDefault(candidate => candidate.Id == created.Value);

                return roomType is null
                    ? Results.Problem(
                        title: "Room type not found",
                        detail: $"Room type '{created.Value}' was created but could not be read back.",
                        statusCode: StatusCodes.Status500InternalServerError)
                    : Results.Created($"/hotels/{id}/room-types", roomType);
            })
            .WithTags("Hotels")
            .WithSummary("Add a room type")
            .WithDescription("Adds a bookable room type to a hotel.")
            .Produces<RoomTypeResponse>(StatusCodes.Status201Created)
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict);
    }
}
