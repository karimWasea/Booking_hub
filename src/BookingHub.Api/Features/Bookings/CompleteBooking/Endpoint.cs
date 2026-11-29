using BookingHub.Api.Endpoints;
using BookingHub.Api.Extensions;
using BookingHub.Application.Dtos;
using BookingHub.Application.Features.Bookings.CompleteBooking;
using BookingHub.Application.Features.Bookings.GetBookingById;
using BookingHub.Domain.Primitives;
using Mediator;

namespace BookingHub.Api.Features.Bookings.CompleteBooking;

internal sealed class CompleteBookingEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPost("/bookings/{id:guid}/complete", async (
                Guid id,
                ISender sender,
                CancellationToken cancellationToken) =>
            {
                Result<Guid> completed = await sender.Send(
                    new CompleteBookingCommand(id),
                    cancellationToken);

                if (completed.IsFailure)
                {
                    return completed.Error!.ToHttpResult();
                }

                Result<BookingResponse> booking = await sender.Send(
                    new GetBookingByIdQuery(completed.Value),
                    cancellationToken);

                return booking.IsSuccess
                    ? Results.Ok(booking.Value)
                    : booking.Error!.ToHttpResult();
            })
            .WithTags("Bookings")
            .WithSummary("Complete a booking")
            .WithDescription("Moves a confirmed booking to the completed state.")
            .Produces<BookingResponse>()
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict);
    }
}
