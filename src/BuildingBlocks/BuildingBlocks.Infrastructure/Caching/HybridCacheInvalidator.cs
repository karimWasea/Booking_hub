using BookingHub.BuildingBlocks.Application.Abstractions.Caching;
using Microsoft.Extensions.Caching.Hybrid;

namespace BookingHub.BuildingBlocks.Infrastructure.Caching;

public sealed class HybridCacheInvalidator(HybridCache cache) : ICacheInvalidator
{
    public ValueTask RemoveAsync(string key, CancellationToken cancellationToken = default) =>
        cache.RemoveAsync(key, cancellationToken);
}
