using BookingHub.BuildingBlocks.Domain.Primitives;
using BookingHub.Modules.Tenants.Application.Features.Settings;
using BookingHub.Modules.Tenants.Contracts;
using Mediator;

namespace BookingHub.Modules.Tenants.Application.Services;

public sealed class TenantSettingsApi(ISender sender) : ITenantSettingsApi
{
    public async Task<TenantSettingsDto?> GetSettingsAsync(
        Guid tenantId,
        CancellationToken cancellationToken = default)
    {
        if (tenantId == Guid.Empty)
        {
            return null;
        }

        Result<TenantSettingsDto> result = await sender.Send(
            new GetTenantSettingsQuery(tenantId),
            cancellationToken);

        return result.IsSuccess ? result.Value : null;
    }
}
