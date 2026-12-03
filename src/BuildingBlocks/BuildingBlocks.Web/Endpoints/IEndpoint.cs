using Microsoft.AspNetCore.Routing;

namespace BookingHub.BuildingBlocks.Web.Endpoints;

public interface IEndpoint
{
    void MapEndpoint(IEndpointRouteBuilder app);
}
