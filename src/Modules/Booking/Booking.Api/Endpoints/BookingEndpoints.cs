using BookingHub.BuildingBlocks.Domain.Primitives;
using BookingHub.BuildingBlocks.Web.Endpoints;
using BookingHub.BuildingBlocks.Web.Extensions;
using BookingHub.BuildingBlocks.Web.Security;
using BookingHub.Modules.Booking.Application.Features.Bookings.CancelBooking;
using BookingHub.Modules.Booking.Application.Features.Bookings.CompleteBooking;
using BookingHub.Modules.Booking.Application.Features.Bookings.CreateBooking;
using BookingHub.Modules.Booking.Application.Features.Bookings.GetBookingById;
using BookingHub.Modules.Booking.Contracts.Dtos;
using Mediator;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

namespace BookingHub.Modules.Booking.Api.Endpoints;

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
            .RequireAuthorization(BookingHubPolicies.BookingAccess)
            .Produces<BookingResponse>(StatusCodes.Status201Created)
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict);
    }
}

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
            .WithSummary("Get booking by ID")
            .WithDescription("Returns the details of a single booking.")
            .RequireAuthorization(BookingHubPolicies.BookingAccess)
            .Produces<BookingResponse>()
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status404NotFound);
    }
}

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
            .RequireAuthorization(BookingHubPolicies.BookingAccess)
            .Produces<BookingResponse>()
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict);
    }
}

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
            .WithDescription("Transitions a confirmed booking to completed once the stay finishes.")
            .RequireAuthorization(BookingHubPolicies.BookingAccess)
            .Produces<BookingResponse>()
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict);
    }
}
