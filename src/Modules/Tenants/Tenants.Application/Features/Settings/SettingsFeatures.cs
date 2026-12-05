using BookingHub.BuildingBlocks.Application.Abstractions.Caching;
using BookingHub.BuildingBlocks.Application.Abstractions.Messaging;
using BookingHub.BuildingBlocks.Application.Abstractions.Security;
using BookingHub.BuildingBlocks.Application.Common.Caching;
using BookingHub.BuildingBlocks.Domain.Primitives;
using BookingHub.Modules.Tenants.Application.Abstractions;
using BookingHub.Modules.Tenants.Application.Features.Tenants;
using BookingHub.Modules.Tenants.Contracts;
using BookingHub.Modules.Tenants.Domain.Entities;
using BookingHub.Modules.Tenants.Domain.Identifiers;
using FluentValidation;
using Mediator;

namespace BookingHub.Modules.Tenants.Application.Features.Settings;

public sealed record GetTenantSettingsQuery(Guid TenantId)
    : IQuery<Result<TenantSettingsDto>>, ICacheableQuery
{
    public string CacheKey => TenantsModuleConstants.TenantSettingsCacheKey(TenantId);
    public TimeSpan? Expiration => TimeSpan.FromMinutes(5);
}

public sealed class GetTenantSettingsQueryHandler(ITenantRepository tenantRepository)
    : IQueryHandler<GetTenantSettingsQuery, Result<TenantSettingsDto>>
{
    public async ValueTask<Result<TenantSettingsDto>> Handle(
        GetTenantSettingsQuery query,
        CancellationToken cancellationToken)
    {
        Tenant? tenant = await tenantRepository.GetByIdAsync(TenantId.From(query.TenantId), cancellationToken);
        if (tenant is null)
        {
            return Result<TenantSettingsDto>.Failure(Error.NotFound(
                "Tenant.NotFound",
                "Tenant not found",
                $"Tenant '{query.TenantId}' was not found."));
        }

        return Result<TenantSettingsDto>.Success(TenantMapper.ToSettingsDto(tenant.Id.Value, tenant.Settings));
    }
}

public sealed record UpdateTenantSettingsCommand(
    string Currency,
    decimal MarkupPercent,
    string Language,
    IReadOnlyList<string> EnabledProviders) : ICommand<Result<TenantSettingsDto>>, IModuleCommand
{
    public string ModuleName => TenantsModuleConstants.ModuleName;
}

public sealed class UpdateTenantSettingsCommandValidator : AbstractValidator<UpdateTenantSettingsCommand>
{
    public UpdateTenantSettingsCommandValidator()
    {
        RuleFor(x => x.Currency)
            .NotEmpty()
            .Length(3)
            .Matches("^[A-Za-z]{3}$")
            .WithMessage("Currency must be a 3-letter ISO code.");

        RuleFor(x => x.MarkupPercent)
            .InclusiveBetween(0m, 100m);

        RuleFor(x => x.Language)
            .NotEmpty()
            .MaximumLength(TenantSettings.MaxLanguageLength);
    }
}

public sealed class UpdateTenantSettingsCommandHandler(
    ITenantContext tenantContext,
    ITenantRepository tenantRepository,
    ITenantsUnitOfWork unitOfWork,
    ICacheInvalidator cacheInvalidator,
    TimeProvider timeProvider) : ICommandHandler<UpdateTenantSettingsCommand, Result<TenantSettingsDto>>
{
    public async ValueTask<Result<TenantSettingsDto>> Handle(
        UpdateTenantSettingsCommand command,
        CancellationToken cancellationToken)
    {
        if (!tenantContext.HasTenant)
        {
            return Result<TenantSettingsDto>.Failure(Error.Validation(
                "Tenant.Required",
                "TenantId",
                "A tenant context is required to update settings."));
        }

        Guid tenantId = tenantContext.TenantId!.Value;
        Tenant? tenant = await tenantRepository.GetByIdAsync(TenantId.From(tenantId), cancellationToken);
        if (tenant is null)
        {
            return Result<TenantSettingsDto>.Failure(Error.NotFound(
                "Tenant.NotFound",
                "Tenant not found",
                $"Tenant '{tenantId}' was not found."));
        }

        Result updateResult = tenant.UpdateSettings(
            command.Currency,
            command.MarkupPercent,
            command.Language,
            command.EnabledProviders,
            timeProvider.GetUtcNow());

        if (updateResult.IsFailure)
        {
            return Result<TenantSettingsDto>.Failure(updateResult.Error!);
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
        await cacheInvalidator.RemoveAsync(TenantsModuleConstants.TenantSettingsCacheKey(tenantId), cancellationToken);

        return Result<TenantSettingsDto>.Success(TenantMapper.ToSettingsDto(tenant.Id.Value, tenant.Settings));
    }
}
