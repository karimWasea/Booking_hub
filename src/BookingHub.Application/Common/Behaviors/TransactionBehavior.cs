using BookingHub.Application.Abstractions.Persistence;
using BookingHub.Domain.Primitives;
using Mediator;

namespace BookingHub.Application.Common.Behaviors;

/// <summary>
/// Wraps every command in one database transaction. Queries are never wrapped.
/// The unit of work buffers domain events until the transaction commits, so
/// notification handlers only see committed data.
/// </summary>
public sealed class TransactionBehavior<TRequest, TResponse>(IUnitOfWork unitOfWork)
    : IPipelineBehavior<TRequest, TResponse>
    where TRequest : IMessage
{
    public async ValueTask<TResponse> Handle(
        TRequest message,
        MessageHandlerDelegate<TRequest, TResponse> next,
        CancellationToken cancellationToken)
    {
        if (message is not IBaseCommand)
        {
            return await next(message, cancellationToken);
        }

        await using IUnitOfWorkTransaction transaction =
            await unitOfWork.BeginTransactionAsync(cancellationToken);

        TResponse response;
        try
        {
            response = await next(message, cancellationToken);
        }
        catch
        {
            await transaction.RollbackAsync(cancellationToken);
            throw;
        }

        if (response is IResult { IsFailure: true })
        {
            await transaction.RollbackAsync(cancellationToken);
            return response;
        }

        await transaction.CommitAsync(cancellationToken);
        return response;
    }
}
