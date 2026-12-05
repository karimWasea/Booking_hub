using BookingHub.BuildingBlocks.Application.Abstractions.Security;
using BookingHub.BuildingBlocks.Domain.Primitives;
using BookingHub.BuildingBlocks.Web.Endpoints;
using BookingHub.BuildingBlocks.Web.Extensions;
using BookingHub.BuildingBlocks.Web.Security;
using BookingHub.Modules.Tenants.Application.Features.Members;
using BookingHub.Modules.Tenants.Application.Features.Settings;
using BookingHub.Modules.Tenants.Application.Features.Tenants;
using BookingHub.Modules.Tenants.Contracts;
using Mediator;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

namespace BookingHub.Modules.Tenants.Api.Endpoints;

internal sealed class CreateTenantEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPost("/tenants", async (
                CreateTenantRequest request,
                ISender sender,
                CancellationToken cancellationToken) =>
            {
                Result<TenantResponse> result = await sender.Send(
                    new CreateTenantCommand(request.Name, request.Slug, request.Plan),
                    cancellationToken);

                return result.IsSuccess
                    ? Results.Created($"/tenants/{result.Value!.Id}", result.Value)
                    : result.Error!.ToHttpResult();
            })
            .WithTags("Tenants")
            .WithSummary("Onboard a new travel agency (tenant)")
            .WithDescription("Creates a new tenant agency with default settings and publishes TenantCreatedIntegrationEvent.")
            .RequireAuthorization(BookingHubPolicies.PlatformAdmin)
            .WithMetadata(new PlatformScopeMetadata())
            .Produces<TenantResponse>(StatusCodes.Status201Created)
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status409Conflict);
    }
}

internal sealed class GetAllTenantsEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapGet("/tenants", async (ISender sender, CancellationToken cancellationToken) =>
            {
                IReadOnlyList<TenantResponse> tenants = await sender.Send(
                    new GetAllTenantsQuery(),
                    cancellationToken);
                return Results.Ok(tenants);
            })
            .WithTags("Tenants")
            .WithSummary("List all onboarded tenants")
            .RequireAuthorization(BookingHubPolicies.PlatformAdmin)
            .WithMetadata(new PlatformScopeMetadata())
            .Produces<IReadOnlyList<TenantResponse>>()
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden);
    }
}

internal sealed class InviteMemberEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPost("/tenants/members/invite", async (
                InviteMemberRequest request,
                ISender sender,
                CancellationToken cancellationToken) =>
            {
                Result<TenantMembershipResponse> result = await sender.Send(
                    new InviteMemberCommand(request.Email, request.FirstName, request.LastName, request.Role),
                    cancellationToken);

                return result.IsSuccess
                    ? Results.Created($"/tenants/members/{result.Value!.Id}", result.Value)
                    : result.Error!.ToHttpResult();
            })
            .WithTags("Tenants")
            .WithSummary("Invite a user to the current tenant")
            .WithDescription("Creates the user in Keycloak with the tenant_id attribute, assigns the role, sends an invite email, and stores membership.")
            .RequireAuthorization(BookingHubPolicies.TenantAdmin)
            .Produces<TenantMembershipResponse>(StatusCodes.Status201Created)
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status409Conflict);
    }
}

internal sealed class GetTenantMembersEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapGet("/tenants/members", async (ISender sender, CancellationToken cancellationToken) =>
            {
                Result<IReadOnlyList<TenantMembershipResponse>> result = await sender.Send(
                    new GetTenantMembersQuery(),
                    cancellationToken);

                return result.IsSuccess
                    ? Results.Ok(result.Value)
                    : result.Error!.ToHttpResult();
            })
            .WithTags("Tenants")
            .WithSummary("List members of the current tenant")
            .RequireAuthorization(BookingHubPolicies.TenantAdmin)
            .Produces<IReadOnlyList<TenantMembershipResponse>>()
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden);
    }
}

internal sealed class GetTenantSettingsEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapGet("/tenant/settings", async (
                ITenantContext tenantContext,
                ISender sender,
                CancellationToken cancellationToken) =>
            {
                if (!tenantContext.HasTenant)
                {
                    return Error.Validation("Tenant.Required", "TenantId", "Tenant context is required.").ToHttpResult();
                }

                Result<TenantSettingsDto> result = await sender.Send(
                    new GetTenantSettingsQuery(tenantContext.TenantId!.Value),
                    cancellationToken);

                return result.IsSuccess
                    ? Results.Ok(result.Value)
                    : result.Error!.ToHttpResult();
            })
            .WithTags("Tenants")
            .WithSummary("Get current tenant settings (currency, markup %, language, providers)")
            .RequireAuthorization(BookingHubPolicies.TenantAdmin)
            .Produces<TenantSettingsDto>()
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status404NotFound);
    }
}

internal sealed class UpdateTenantSettingsEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPut("/tenant/settings", async (
                UpdateTenantSettingsRequest request,
                ISender sender,
                CancellationToken cancellationToken) =>
            {
                Result<TenantSettingsDto> result = await sender.Send(
                    new UpdateTenantSettingsCommand(
                        request.Currency,
                        request.MarkupPercent,
                        request.Language,
                        request.EnabledProviders ?? ["direct"]),
                    cancellationToken);

                return result.IsSuccess
                    ? Results.Ok(result.Value)
                    : result.Error!.ToHttpResult();
            })
            .WithTags("Tenants")
            .WithSummary("Update current tenant settings (currency, markup %, language, providers)")
            .RequireAuthorization(BookingHubPolicies.TenantAdmin)
            .Produces<TenantSettingsDto>()
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status404NotFound);
    }
}
