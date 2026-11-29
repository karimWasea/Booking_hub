using BookingHub.Api.Endpoints;
using BookingHub.Api.Extensions;
using BookingHub.Application.Dtos;
using BookingHub.Application.Features.Bookings.CancelBooking;
using BookingHub.Application.Features.Bookings.GetBookingById;
using BookingHub.Domain.Primitives;
using Mediator;

namespace BookingHub.Api.Features.Bookings.CancelBooking;

internal sealed class CancelBookingEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPost("/bookings/{id:guid}/cancel", async (
                Guid id,
                ISender sender,
                CancellationToken cancellationToken) =>
            {
                Result<Guid> cancelled = await sender.Send(
                    new CancelBookingCommand(id),
                    cancellationToken);

                if (cancelled.IsFailure)
                {
                    return cancelled.Error!.ToHttpResult();
                }

                Result<BookingResponse> booking = await sender.Send(
                    new GetBookingByIdQuery(cancelled.Value),
                    cancellationToken);

                return booking.IsSuccess
                    ? Results.Ok(booking.Value)
                    : booking.Error!.ToHttpResult();
            })
            .WithTags("Bookings")
            .WithSummary("Cancel a booking")
            .WithDescription("Cancels an active booking, releases inventory and computes the cancellation fee.")
            .Produces<BookingResponse>()
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict);
    }
}
