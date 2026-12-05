using BookingHub.BuildingBlocks.Application.Abstractions.Messaging;
using BookingHub.BuildingBlocks.Application.Abstractions.Security;
using BookingHub.BuildingBlocks.Domain.Primitives;
using BookingHub.Modules.Tenants.Application.Abstractions;
using BookingHub.Modules.Tenants.Contracts;
using BookingHub.Modules.Tenants.Domain.Entities;
using BookingHub.Modules.Tenants.Domain.Identifiers;
using FluentValidation;
using Mediator;

namespace BookingHub.Modules.Tenants.Application.Features.Members;

public sealed record InviteMemberCommand(
    string Email,
    string FirstName,
    string LastName,
    string Role) : ICommand<Result<TenantMembershipResponse>>, IModuleCommand
{
    public string ModuleName => TenantsModuleConstants.ModuleName;
}

public sealed class InviteMemberCommandValidator : AbstractValidator<InviteMemberCommand>
{
    public InviteMemberCommandValidator()
    {
        RuleFor(x => x.Email).NotEmpty().EmailAddress().MaximumLength(TenantMembership.MaxEmailLength);
        RuleFor(x => x.FirstName).NotEmpty().MaximumLength(100);
        RuleFor(x => x.LastName).NotEmpty().MaximumLength(100);
        RuleFor(x => x.Role)
            .Must(r => r is not null && r.Trim().ToLowerInvariant() is "agent" or "tenant-admin")
            .WithMessage("Role must be 'agent' or 'tenant-admin'.");
    }
}

public sealed class InviteMemberCommandHandler(
    ITenantContext tenantContext,
    ITenantRepository tenantRepository,
    ITenantMembershipRepository membershipRepository,
    IKeycloakAdminClient keycloakAdminClient,
    ITenantsUnitOfWork unitOfWork,
    TimeProvider timeProvider) : ICommandHandler<InviteMemberCommand, Result<TenantMembershipResponse>>
{
    public async ValueTask<Result<TenantMembershipResponse>> Handle(
        InviteMemberCommand command,
        CancellationToken cancellationToken)
    {
        if (!tenantContext.HasTenant)
        {
            return Result<TenantMembershipResponse>.Failure(Error.Validation(
                "Tenant.Required",
                "TenantId",
                "A tenant context is required to invite members."));
        }

        Guid tenantId = tenantContext.TenantId!.Value;
        Tenant? tenant = await tenantRepository.GetByIdAsync(TenantId.From(tenantId), cancellationToken);
        if (tenant is null)
        {
            return Result<TenantMembershipResponse>.Failure(Error.NotFound(
                "Tenant.NotFound",
                "Tenant not found",
                $"Tenant '{tenantId}' was not found."));
        }

        string normalizedEmail = command.Email.Trim().ToLowerInvariant();
        if (await membershipRepository.ExistsAsync(tenantId, normalizedEmail, cancellationToken))
        {
            return Result<TenantMembershipResponse>.Failure(Error.Conflict(
                "TenantMembership.AlreadyExists",
                "Member already exists",
                $"User '{normalizedEmail}' is already a member of this tenant."));
        }

        string normalizedRole = command.Role.Trim().ToLowerInvariant();
        string keycloakUserId = await keycloakAdminClient.CreateAndInviteUserAsync(
            tenantId,
            normalizedEmail,
            command.FirstName.Trim(),
            command.LastName.Trim(),
            normalizedRole,
            cancellationToken);

        Result<TenantMembership> membershipResult = TenantMembership.Create(
            tenantId,
            keycloakUserId,
            normalizedEmail,
            normalizedRole,
            timeProvider.GetUtcNow());

        if (membershipResult.IsFailure)
        {
            return Result<TenantMembershipResponse>.Failure(membershipResult.Error!);
        }

        TenantMembership membership = membershipResult.Value!;
        await membershipRepository.AddAsync(membership, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result<TenantMembershipResponse>.Success(ToResponse(membership));
    }

    internal static TenantMembershipResponse ToResponse(TenantMembership m) =>
        new(m.Id.Value, m.TenantId, m.KeycloakUserId, m.Email, m.Role, m.Status, m.InvitedAtUtc);
}

public sealed record GetTenantMembersQuery : IQuery<Result<IReadOnlyList<TenantMembershipResponse>>>;

public sealed class GetTenantMembersQueryHandler(
    ITenantContext tenantContext,
    ITenantMembershipRepository membershipRepository)
    : IQueryHandler<GetTenantMembersQuery, Result<IReadOnlyList<TenantMembershipResponse>>>
{
    public async ValueTask<Result<IReadOnlyList<TenantMembershipResponse>>> Handle(
        GetTenantMembersQuery query,
        CancellationToken cancellationToken)
    {
        if (!tenantContext.HasTenant)
        {
            return Result<IReadOnlyList<TenantMembershipResponse>>.Failure(Error.Validation(
                "Tenant.Required",
                "TenantId",
                "A tenant context is required."));
        }

        IReadOnlyList<TenantMembership> members = await membershipRepository.GetByTenantAsync(
            tenantContext.TenantId!.Value,
            cancellationToken);

        return Result<IReadOnlyList<TenantMembershipResponse>>.Success(
            members.Select(InviteMemberCommandHandler.ToResponse).ToList());
    }
}
