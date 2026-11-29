using BookingHub.Api.Endpoints;
using BookingHub.Api.Extensions;
using BookingHub.Application.Dtos;
using BookingHub.Application.Features.Bookings.GetBookingById;
using BookingHub.Domain.Primitives;
using Mediator;

namespace BookingHub.Api.Features.Bookings.GetBookingById;

internal sealed class GetBookingByIdEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapGet("/bookings/{id:guid}", async (
                Guid id,
                ISender sender,
                CancellationToken cancellationToken) =>
            {
                Result<BookingResponse> result = await sender.Send(
                    new GetBookingByIdQuery(id),
                    cancellationToken);

                return result.IsSuccess
                    ? Results.Ok(result.Value)
                    : result.Error!.ToHttpResult();
            })
            .WithTags("Bookings")
            .WithSummary("Get a booking by id")
            .WithDescription("Returns the confirmation details for one booking.")
            .Produces<BookingResponse>()
            .ProducesProblem(StatusCodes.Status404NotFound);
    }
}
