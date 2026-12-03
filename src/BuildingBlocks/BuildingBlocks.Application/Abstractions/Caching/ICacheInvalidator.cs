namespace BookingHub.BuildingBlocks.Application.Abstractions.Caching;

public interface ICacheInvalidator
{
    ValueTask RemoveAsync(string key, CancellationToken cancellationToken = default);
}
