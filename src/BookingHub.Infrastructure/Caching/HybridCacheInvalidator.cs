using BookingHub.Application.Abstractions.Caching;
using Microsoft.Extensions.Caching.Hybrid;

namespace BookingHub.Infrastructure.Caching;

public sealed class HybridCacheInvalidator(HybridCache cache) : ICacheInvalidator
{
    public async Task RemoveAsync(string key, CancellationToken cancellationToken = default) =>
        await cache.RemoveAsync(key, cancellationToken);
}
