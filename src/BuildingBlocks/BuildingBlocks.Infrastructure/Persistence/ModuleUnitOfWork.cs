using BookingHub.BuildingBlocks.Application.Abstractions.Events;
using BookingHub.BuildingBlocks.Application.Abstractions.Persistence;
using BookingHub.BuildingBlocks.Domain.Primitives;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Npgsql;

namespace BookingHub.BuildingBlocks.Infrastructure.Persistence;

/// <summary>
/// Generic EF Core unit of work shared by every module's DbContext. Translates
/// PostgreSQL concurrency/unique/FK errors into <see cref="PersistenceConflictException"/>
/// and buffers domain events until the surrounding transaction commits.
/// </summary>
public abstract class ModuleUnitOfWork<TDbContext>(
    TDbContext dbContext,
    IDomainEventDispatcher domainEventDispatcher) : IUnitOfWork
    where TDbContext : DbContext
{
    private readonly List<IDomainEvent> _pendingEvents = [];

    public async Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
    {
        List<IHasDomainEvents> aggregatesWithEvents = dbContext.ChangeTracker
            .Entries<IHasDomainEvents>()
            .Select(entry => entry.Entity)
            .Where(entity => entity.DomainEvents.Count > 0)
            .ToList();

        List<IDomainEvent> events = aggregatesWithEvents
            .SelectMany(aggregate => aggregate.DomainEvents)
            .ToList();

        int affectedRows;
        try
        {
            affectedRows = await dbContext.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException ex)
        {
            throw new PersistenceConflictException(
                PersistenceConflictKind.ConcurrencyConflict,
                "A concurrency conflict occurred while saving changes.",
                ex);
        }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException pgEx)
        {
            if (pgEx.SqlState == PostgresErrorCodes.UniqueViolation)
            {
                throw new PersistenceConflictException(
                    PersistenceConflictKind.UniqueViolation,
                    "A unique constraint was violated while saving changes.",
                    ex);
            }

            if (pgEx.SqlState == PostgresErrorCodes.ForeignKeyViolation)
            {
                throw new PersistenceConflictException(
                    PersistenceConflictKind.ForeignKeyViolation,
                    "A foreign key constraint prevented saving changes.",
                    ex);
            }

            throw;
        }

        foreach (IHasDomainEvents aggregate in aggregatesWithEvents)
        {
            aggregate.ClearDomainEvents();
        }

        if (events.Count > 0)
        {
            if (dbContext.Database.CurrentTransaction is null)
            {
                await domainEventDispatcher.DispatchAsync(events, cancellationToken);
            }
            else
            {
                _pendingEvents.AddRange(events);
            }
        }

        return affectedRows;
    }

    public async Task<IUnitOfWorkTransaction> BeginTransactionAsync(
        CancellationToken cancellationToken = default)
    {
        IDbContextTransaction transaction = await dbContext.Database.BeginTransactionAsync(cancellationToken);
        return new UnitOfWorkTransaction(this, transaction);
    }

    private async Task DispatchPendingEventsAsync(CancellationToken cancellationToken)
    {
        if (_pendingEvents.Count == 0)
        {
            return;
        }

        List<IDomainEvent> eventsToDispatch = [.. _pendingEvents];
        _pendingEvents.Clear();

        await domainEventDispatcher.DispatchAsync(eventsToDispatch, cancellationToken);
    }

    private void ClearPendingEvents() => _pendingEvents.Clear();

    private sealed class UnitOfWorkTransaction(
        ModuleUnitOfWork<TDbContext> unitOfWork,
        IDbContextTransaction transaction) : IUnitOfWorkTransaction
    {
        private bool _committed;

        public async Task CommitAsync(CancellationToken cancellationToken = default)
        {
            await transaction.CommitAsync(cancellationToken);
            _committed = true;
            await unitOfWork.DispatchPendingEventsAsync(cancellationToken);
        }

        public async Task RollbackAsync(CancellationToken cancellationToken = default)
        {
            unitOfWork.ClearPendingEvents();
            await transaction.RollbackAsync(cancellationToken);
        }

        public async ValueTask DisposeAsync()
        {
            if (!_committed)
            {
                unitOfWork.ClearPendingEvents();
            }

            await transaction.DisposeAsync();
        }
    }
}
