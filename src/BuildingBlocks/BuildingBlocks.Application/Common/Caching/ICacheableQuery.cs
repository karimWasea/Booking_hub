namespace BookingHub.BuildingBlocks.Application.Common.Caching;

/// <summary>
/// Marks a query whose successful payload can be served from the hybrid cache.
/// Only queries should implement this marker.
/// </summary>
public interface ICacheableQuery
{
    string CacheKey { get; }

    TimeSpan? Expiration => null;

    IReadOnlyCollection<string>? Tags => null;
}
