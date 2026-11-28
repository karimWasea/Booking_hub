namespace BookingHub.Application.Abstractions.Persistence;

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
