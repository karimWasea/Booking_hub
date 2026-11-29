using BookingHub.Api.Endpoints;
using BookingHub.Api.Extensions;
using BookingHub.Application.Dtos;
using BookingHub.Application.Features.Hotels.CreateHotel;
using BookingHub.Application.Features.Hotels.GetHotelById;
using BookingHub.Domain.Primitives;
using Mediator;

namespace BookingHub.Api.Features.Hotels.CreateHotel;

internal sealed class CreateHotelEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPost("/hotels", async (
                CreateHotelRequest request,
                ISender sender,
                CancellationToken cancellationToken) =>
            {
                Result<Guid> created = await sender.Send(
                    new CreateHotelCommand(
                        request.Name,
                        request.City,
                        request.Address,
                        request.Stars,
                        request.Description),
                    cancellationToken);

                if (created.IsFailure)
                {
                    return created.Error!.ToHttpResult();
                }

                Result<HotelResponse> hotel = await sender.Send(
                    new GetHotelByIdQuery(created.Value),
                    cancellationToken);

                return hotel.IsSuccess
                    ? Results.Created($"/hotels/{hotel.Value!.Id}", hotel.Value)
                    : hotel.Error!.ToHttpResult();
            })
            .WithTags("Hotels")
            .WithSummary("Create a hotel")
            .WithDescription("Creates a hotel and returns its generated identifier and details.")
            .Produces<HotelResponse>(StatusCodes.Status201Created)
            .ProducesValidationProblem();
    }
}
