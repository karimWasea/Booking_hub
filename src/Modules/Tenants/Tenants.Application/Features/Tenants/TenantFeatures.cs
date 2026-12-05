using BookingHub.BuildingBlocks.Application.Abstractions.Messaging;
using BookingHub.BuildingBlocks.Domain.Primitives;
using BookingHub.Modules.Tenants.Application.Abstractions;
using BookingHub.Modules.Tenants.Contracts;
using BookingHub.Modules.Tenants.Domain.Entities;
using BookingHub.Modules.Tenants.Domain.Identifiers;
using FluentValidation;
using Mediator;

namespace BookingHub.Modules.Tenants.Application.Features.Tenants;

public sealed record CreateTenantCommand(
    string Name,
    string Slug,
    string Plan) : ICommand<Result<TenantResponse>>, IModuleCommand
{
    public string ModuleName => TenantsModuleConstants.ModuleName;
}

public sealed class CreateTenantCommandValidator : AbstractValidator<CreateTenantCommand>
{
    public CreateTenantCommandValidator()
    {
        RuleFor(x => x.Name).NotEmpty().MaximumLength(Tenant.MaxNameLength);
        RuleFor(x => x.Slug).NotEmpty().MaximumLength(Tenant.MaxSlugLength)
            .Matches("^[a-z0-9]+(?:-[a-z0-9]+)*$")
            .WithMessage("Slug must be lowercase alphanumeric with hyphens.");
        RuleFor(x => x.Plan)
            .Must(p => Enum.TryParse<TenantPlan>(p, ignoreCase: true, out _))
            .WithMessage("Plan must be Starter, Professional, or Enterprise.");
    }
}

public sealed class CreateTenantCommandHandler(
    ITenantRepository tenantRepository,
    ITenantsUnitOfWork unitOfWork,
    TimeProvider timeProvider) : ICommandHandler<CreateTenantCommand, Result<TenantResponse>>
{
    public async ValueTask<Result<TenantResponse>> Handle(
        CreateTenantCommand command,
        CancellationToken cancellationToken)
    {
        string normalizedSlug = command.Slug.Trim().ToLowerInvariant();
        if (await tenantRepository.SlugExistsAsync(normalizedSlug, cancellationToken))
        {
            return Result<TenantResponse>.Failure(Error.Conflict(
                "Tenant.DuplicateSlug",
                "Duplicate tenant slug",
                $"A tenant with slug '{normalizedSlug}' already exists."));
        }

        if (!Enum.TryParse<TenantPlan>(command.Plan, ignoreCase: true, out TenantPlan plan))
        {
            return Result<TenantResponse>.Failure(Error.Validation(
                "Tenant.InvalidPlan",
                nameof(command.Plan),
                "Plan must be Starter, Professional, or Enterprise."));
        }

        Result<Tenant> created = Tenant.Create(
            command.Name,
            normalizedSlug,
            plan,
            timeProvider.GetUtcNow());

        if (created.IsFailure)
        {
            return Result<TenantResponse>.Failure(created.Error!);
        }

        Tenant tenant = created.Value!;
        await tenantRepository.AddAsync(tenant, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result<TenantResponse>.Success(TenantMapper.ToResponse(tenant));
    }
}

public sealed record GetAllTenantsQuery : IQuery<IReadOnlyList<TenantResponse>>;

public sealed class GetAllTenantsQueryHandler(ITenantRepository tenantRepository)
    : IQueryHandler<GetAllTenantsQuery, IReadOnlyList<TenantResponse>>
{
    public async ValueTask<IReadOnlyList<TenantResponse>> Handle(
        GetAllTenantsQuery query,
        CancellationToken cancellationToken)
    {
        IReadOnlyList<Tenant> tenants = await tenantRepository.GetAllAsync(cancellationToken);
        return tenants.Select(TenantMapper.ToResponse).ToList();
    }
}

internal static class TenantMapper
{
    public static TenantResponse ToResponse(Tenant tenant) =>
        new(
            tenant.Id.Value,
            tenant.Name,
            tenant.Slug,
            tenant.Status.ToString(),
            tenant.Plan.ToString(),
            ToSettingsDto(tenant.Id.Value, tenant.Settings),
            tenant.CreatedAtUtc);

    public static TenantSettingsDto ToSettingsDto(Guid tenantId, TenantSettings settings) =>
        new(
            tenantId,
            settings.Currency,
            settings.MarkupPercent,
            settings.Language,
            settings.GetEnabledProviderList());
}
