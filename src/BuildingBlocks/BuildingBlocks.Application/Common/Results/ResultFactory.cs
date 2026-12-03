using System.Reflection;
using BookingHub.BuildingBlocks.Domain.Primitives;

namespace BookingHub.BuildingBlocks.Application.Common.Results;

/// <summary>
/// Creates a failed <see cref="Result"/> or <see cref="Result{T}"/> when only the
/// closed response type is known (as happens inside open-generic pipeline behaviors).
/// </summary>
public static class ResultFactory
{
    public static TResponse Failure<TResponse>(Error error)
    {
        ArgumentNullException.ThrowIfNull(error);

        if (typeof(TResponse) == typeof(Result))
        {
            return (TResponse)(object)Result.Failure(error);
        }

        if (typeof(TResponse).IsGenericType &&
            typeof(TResponse).GetGenericTypeDefinition() == typeof(Result<>))
        {
            Type payloadType = typeof(TResponse).GetGenericArguments()[0];
            Type closedResultType = typeof(Result<>).MakeGenericType(payloadType);

            MethodInfo failureMethod = closedResultType
                .GetMethods(BindingFlags.Public | BindingFlags.Static)
                .Single(method =>
                    method.Name == nameof(Result<object>.Failure) &&
                    method.DeclaringType == closedResultType);

            return (TResponse)failureMethod.Invoke(null, [error])!;
        }

        throw new InvalidOperationException(
            $"Cannot create a failed result for response type '{typeof(TResponse).FullName}'.");
    }
}
