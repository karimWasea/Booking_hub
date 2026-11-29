namespace BookingHub.Application.Abstractions.Caching;

public interface ICacheInvalidator
{
    Task RemoveAsync(string key, CancellationToken cancellationToken = default);
}
