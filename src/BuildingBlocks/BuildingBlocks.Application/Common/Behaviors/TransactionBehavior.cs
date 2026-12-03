using BookingHub.BuildingBlocks.Application.Abstractions.Messaging;
using BookingHub.BuildingBlocks.Application.Abstractions.Persistence;
using BookingHub.BuildingBlocks.Domain.Primitives;
using Mediator;

namespace BookingHub.BuildingBlocks.Application.Common.Behaviors;

/// <summary>
/// Wraps every module command in one database transaction on that module's own
/// <see cref="IUnitOfWork"/>. Queries are never wrapped. The module unit of work
/// buffers domain events until the transaction commits so downstream handlers
/// always observe committed data.
/// </summary>
public sealed class TransactionBehavior<TRequest, TResponse>(
    IUnitOfWorkResolver unitOfWorkResolver) : IPipelineBehavior<TRequest, TResponse>
    where TRequest : IMessage
{
    public async ValueTask<TResponse> Handle(
        TRequest message,
        MessageHandlerDelegate<TRequest, TResponse> next,
        CancellationToken cancellationToken)
    {
        if (message is not IModuleCommand moduleCommand)
        {
            return await next(message, cancellationToken);
        }

        IUnitOfWork? unitOfWork = unitOfWorkResolver.Resolve(moduleCommand.ModuleName);
        if (unitOfWork is null)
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
