namespace BookingHub.BuildingBlocks.Application.Abstractions.Persistence;

public interface IUnitOfWork
{
    Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);

    Task<IUnitOfWorkTransaction> BeginTransactionAsync(CancellationToken cancellationToken = default);
}

public interface IUnitOfWorkTransaction : IAsyncDisposable
{
    Task CommitAsync(CancellationToken cancellationToken = default);

    Task RollbackAsync(CancellationToken cancellationToken = default);
}

public interface IUnitOfWorkResolver
{
    IUnitOfWork? Resolve(string moduleName);
}

public enum PersistenceConflictKind
{
    UniqueViolation,
    ForeignKeyViolation,
    ConcurrencyConflict
}

public sealed class PersistenceConflictException(
    PersistenceConflictKind kind,
    string message,
    Exception innerException) : Exception(message, innerException)
{
    public PersistenceConflictKind Kind { get; } = kind;
}
