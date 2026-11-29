using BookingHub.Api.Endpoints;
using BookingHub.Api.Extensions;
using BookingHub.Application.Dtos;
using BookingHub.Application.Features.Bookings.CreateBooking;
using BookingHub.Application.Features.Bookings.GetBookingById;
using BookingHub.Domain.Primitives;
using Mediator;

namespace BookingHub.Api.Features.Bookings.CreateBooking;

internal sealed class CreateBookingEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPost("/bookings", async (
                CreateBookingRequest request,
                ISender sender,
                CancellationToken cancellationToken) =>
            {
                Result<Guid> created = await sender.Send(
                    new CreateBookingCommand(
                        request.RoomTypeId,
                        request.GuestName,
                        request.GuestEmail,
                        request.CheckIn,
                        request.CheckOut,
                        request.Guests),
                    cancellationToken);

                if (created.IsFailure)
                {
                    return created.Error!.ToHttpResult();
                }

                Result<BookingResponse> booking = await sender.Send(
                    new GetBookingByIdQuery(created.Value),
                    cancellationToken);

                return booking.IsSuccess
                    ? Results.Created($"/bookings/{booking.Value!.Id}", booking.Value)
                    : booking.Error!.ToHttpResult();
            })
            .WithTags("Bookings")
            .WithSummary("Create a booking")
            .WithDescription("Reserves one room for every night of the stay and confirms the booking.")
            .Produces<BookingResponse>(StatusCodes.Status201Created)
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict);
    }
}
