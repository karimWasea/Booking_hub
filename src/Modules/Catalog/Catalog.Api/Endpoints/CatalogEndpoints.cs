using BookingHub.BuildingBlocks.Domain.Primitives;
using BookingHub.BuildingBlocks.Web.Endpoints;
using BookingHub.BuildingBlocks.Web.Extensions;
using BookingHub.BuildingBlocks.Web.Security;
using BookingHub.Modules.Catalog.Application.Features.Hotels.AddRoomType;
using BookingHub.Modules.Catalog.Application.Features.Hotels.ChangeRoomTypePrice;
using BookingHub.Modules.Catalog.Application.Features.Hotels.CreateHotel;
using BookingHub.Modules.Catalog.Application.Features.Hotels.DeleteHotel;
using BookingHub.Modules.Catalog.Application.Features.Hotels.GetAllHotels;
using BookingHub.Modules.Catalog.Application.Features.Hotels.GetHotelById;
using BookingHub.Modules.Catalog.Application.Features.Hotels.GetRoomTypes;
using BookingHub.Modules.Catalog.Application.Features.Hotels.UpdateHotel;
using BookingHub.Modules.Catalog.Contracts.Dtos;
using Mediator;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

namespace BookingHub.Modules.Catalog.Api.Endpoints;

internal sealed class GetAllHotelsEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapGet("/hotels", async (ISender sender, CancellationToken cancellationToken) =>
            {
                IReadOnlyList<HotelResponse> hotels = await sender.Send(
                    new GetAllHotelsQuery(),
                    cancellationToken);
                return Results.Ok(hotels);
            })
            .WithTags("Hotels")
            .WithSummary("List all hotels")
            .WithDescription("Returns all hotels ordered alphabetically by name.")
            .AllowAnonymous()
            .Produces<IReadOnlyList<HotelResponse>>();
    }
}

internal sealed class GetHotelByIdEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapGet("/hotels/{id:guid}", async (
                Guid id,
                ISender sender,
                CancellationToken cancellationToken) =>
            {
                Result<HotelResponse> result = await sender.Send(
                    new GetHotelByIdQuery(id),
                    cancellationToken);

                return result.IsSuccess
                    ? Results.Ok(result.Value)
                    : result.Error!.ToHttpResult();
            })
            .WithTags("Hotels")
            .WithSummary("Get hotel by ID")
            .WithDescription("Returns a single hotel by its identifier, served through HybridCache.")
            .AllowAnonymous()
            .Produces<HotelResponse>()
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status404NotFound);
    }
}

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
            .RequireAuthorization(BookingHubPolicies.CatalogAdmin)
            .WithMetadata(new PlatformScopeMetadata())
            .Produces<HotelResponse>(StatusCodes.Status201Created)
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden);
    }
}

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
            .RequireAuthorization(BookingHubPolicies.CatalogAdmin)
            .WithMetadata(new PlatformScopeMetadata())
            .Produces<HotelResponse>()
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status404NotFound);
    }
}

internal sealed class DeleteHotelEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapDelete("/hotels/{id:guid}", async (
                Guid id,
                ISender sender,
                CancellationToken cancellationToken) =>
            {
                Result result = await sender.Send(new DeleteHotelCommand(id), cancellationToken);
                return result.IsSuccess
                    ? Results.NoContent()
                    : result.Error!.ToHttpResult();
            })
            .WithTags("Hotels")
            .WithSummary("Delete a hotel")
            .WithDescription("Deletes a hotel when no bookings exist for any of its room types.")
            .RequireAuthorization(BookingHubPolicies.CatalogAdmin)
            .WithMetadata(new PlatformScopeMetadata())
            .Produces(StatusCodes.Status204NoContent)
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict);
    }
}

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
            .WithSummary("List room types for a hotel")
            .WithDescription("Returns all room types belonging to a hotel.")
            .AllowAnonymous()
            .Produces<IReadOnlyList<RoomTypeResponse>>()
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status404NotFound);
    }
}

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
            .RequireAuthorization(BookingHubPolicies.CatalogAdmin)
            .WithMetadata(new PlatformScopeMetadata())
            .Produces<RoomTypeResponse>(StatusCodes.Status201Created)
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict);
    }
}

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
            .RequireAuthorization(BookingHubPolicies.CatalogAdmin)
            .WithMetadata(new PlatformScopeMetadata())
            .Produces<RoomTypeResponse>()
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status404NotFound);
    }
}
