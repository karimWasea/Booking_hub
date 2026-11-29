using BookingHub.Api.Endpoints;
using BookingHub.Api.Extensions;
using BookingHub.Application.Dtos;
using BookingHub.Application.Features.Hotels.GetHotelById;
using BookingHub.Application.Features.Hotels.UpdateHotel;
using BookingHub.Domain.Primitives;
using Mediator;

namespace BookingHub.Api.Features.Hotels.UpdateHotel;

internal sealed class UpdateHotelEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPut("/hotels/{id:guid}", async (
                Guid id,
                UpdateHotelRequest request,
                ISender sender,
                CancellationToken cancellationToken) =>
            {
                Result<Guid> updated = await sender.Send(
                    new UpdateHotelCommand(
                        id,
                        request.Name,
                        request.City,
                        request.Address,
                        request.Stars,
                        request.Description),
                    cancellationToken);

                if (updated.IsFailure)
                {
                    return updated.Error!.ToHttpResult();
                }

                Result<HotelResponse> hotel = await sender.Send(
                    new GetHotelByIdQuery(updated.Value),
                    cancellationToken);

                return hotel.IsSuccess
                    ? Results.Ok(hotel.Value)
                    : hotel.Error!.ToHttpResult();
            })
            .WithTags("Hotels")
            .WithSummary("Update a hotel")
            .WithDescription("Updates hotel details and removes the cached hotel entry.")
            .Produces<HotelResponse>()
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status404NotFound);
    }
}
