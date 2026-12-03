namespace BookingHub.BuildingBlocks.Domain.Primitives;

/// <summary>
/// Non-generic view over a <see cref="Result"/> so cross-cutting concerns can inspect
/// success and failure without knowing the response payload type.
/// </summary>
public interface IResult
{
    Error? Error { get; }

    bool IsSuccess { get; }

    bool IsFailure { get; }
}
