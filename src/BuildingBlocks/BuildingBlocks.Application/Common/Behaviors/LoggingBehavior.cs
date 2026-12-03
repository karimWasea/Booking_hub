using BookingHub.BuildingBlocks.Domain.Primitives;
using Mediator;
using Microsoft.Extensions.Logging;

namespace BookingHub.BuildingBlocks.Application.Common.Behaviors;

/// <summary>
/// Logs the request name, duration and outcome. Only technical metadata is logged;
/// request payloads (guest data, payment data, passwords) are never written.
/// </summary>
public sealed class LoggingBehavior<TRequest, TResponse>(
    ILogger<LoggingBehavior<TRequest, TResponse>> logger,
    TimeProvider timeProvider) : IPipelineBehavior<TRequest, TResponse>
    where TRequest : IMessage
{
    private const double SlowRequestThresholdMilliseconds = 500;

    public async ValueTask<TResponse> Handle(
        TRequest message,
        MessageHandlerDelegate<TRequest, TResponse> next,
        CancellationToken cancellationToken)
    {
        long startedAt = timeProvider.GetTimestamp();
        string requestName = typeof(TRequest).Name;

        try
        {
            TResponse response = await next(message, cancellationToken);
            double elapsedMilliseconds = timeProvider.GetElapsedTime(startedAt).TotalMilliseconds;

            if (response is IResult { IsFailure: true } failure)
            {
                logger.LogWarning(
                    "Request {RequestName} failed in {DurationMs:0.0} ms with {ErrorCode}",
                    requestName,
                    elapsedMilliseconds,
                    failure.Error?.Code ?? "Unknown");
            }
            else
            {
                logger.LogInformation(
                    "Request {RequestName} succeeded in {DurationMs:0.0} ms",
                    requestName,
                    elapsedMilliseconds);
            }

            if (elapsedMilliseconds > SlowRequestThresholdMilliseconds)
            {
                logger.LogWarning(
                    "Slow request {RequestName} took {DurationMs:0.0} ms (threshold {ThresholdMs} ms)",
                    requestName,
                    elapsedMilliseconds,
                    SlowRequestThresholdMilliseconds);
            }

            return response;
        }
        catch (Exception exception)
        {
            double elapsedMilliseconds = timeProvider.GetElapsedTime(startedAt).TotalMilliseconds;
            logger.LogError(
                exception,
                "Request {RequestName} threw after {DurationMs:0.0} ms",
                requestName,
                elapsedMilliseconds);
            throw;
        }
    }
}
