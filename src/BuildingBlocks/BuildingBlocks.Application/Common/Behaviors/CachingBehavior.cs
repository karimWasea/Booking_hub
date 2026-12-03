using System.Reflection;
using BookingHub.BuildingBlocks.Application.Common.Caching;
using BookingHub.BuildingBlocks.Domain.Primitives;
using Mediator;
using Microsoft.Extensions.Caching.Hybrid;

namespace BookingHub.BuildingBlocks.Application.Common.Behaviors;

/// <summary>
/// Caches successful payloads for queries marked with <see cref="ICacheableQuery"/>.
/// Failures are never cached. The cache stores the payload, not the Result wrapper,
/// so cached JSON stays a clean API contract.
/// </summary>
public sealed class CachingBehavior<TRequest, TResponse>(HybridCache cache)
    : IPipelineBehavior<TRequest, TResponse>
    where TRequest : IMessage
{
    private static readonly MethodInfo HandleCacheableMethod = typeof(CachingBehavior<TRequest, TResponse>)
        .GetMethod(nameof(HandleCacheableAsync), BindingFlags.NonPublic | BindingFlags.Instance)!;

    public async ValueTask<TResponse> Handle(
        TRequest message,
        MessageHandlerDelegate<TRequest, TResponse> next,
        CancellationToken cancellationToken)
    {
        if (message is not ICacheableQuery cacheableQuery)
        {
            return await next(message, cancellationToken);
        }

        Type responseType = typeof(TResponse);
        if (!responseType.IsGenericType ||
            responseType.GetGenericTypeDefinition() != typeof(Result<>))
        {
            return await next(message, cancellationToken);
        }

        Type payloadType = responseType.GetGenericArguments()[0];
        if (payloadType.IsValueType)
        {
            return await next(message, cancellationToken);
        }

        MethodInfo closedMethod = HandleCacheableMethod.MakeGenericMethod(payloadType);

        object? result = closedMethod.Invoke(
            this,
            [message, next, cacheableQuery, cancellationToken]);

        return await (ValueTask<TResponse>)result!;
    }

    private async ValueTask<TResponse> HandleCacheableAsync<TPayload>(
        TRequest message,
        MessageHandlerDelegate<TRequest, TResponse> next,
        ICacheableQuery cacheableQuery,
        CancellationToken cancellationToken)
        where TPayload : class
    {
        HybridCacheEntryOptions options = new()
        {
            Expiration = cacheableQuery.Expiration ?? TimeSpan.FromMinutes(5),
            LocalCacheExpiration = TimeSpan.FromMinutes(1)
        };

        bool wasMissed = false;
        TResponse? capturedResponse = default;

        TPayload? payload = await cache.GetOrCreateAsync<TPayload?>(
            cacheableQuery.CacheKey,
            async ct =>
            {
                wasMissed = true;
                TResponse response = await next(message, ct);
                capturedResponse = response;

                if (response is Result<TPayload> { IsSuccess: true, Value: not null } ok)
                {
                    return ok.Value;
                }

                return null;
            },
            options,
            cacheableQuery.Tags,
            cancellationToken);

        if (wasMissed)
        {
            if (payload is null)
            {
                await cache.RemoveAsync(cacheableQuery.CacheKey, cancellationToken);
            }

            return capturedResponse!;
        }

        if (payload is not null)
        {
            return (TResponse)(object)Result<TPayload>.Success(payload);
        }

        return await next(message, cancellationToken);
    }
}
