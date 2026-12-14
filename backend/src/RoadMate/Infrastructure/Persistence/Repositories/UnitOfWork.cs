using Microsoft.EntityFrameworkCore;
using RoadMate.Application.Abstractions.Messaging;
using RoadMate.Application.Abstractions.Persistence;
using RoadMate.Application.Common;
using RoadMate.Domain.Abstractions;

namespace RoadMate.Infrastructure.Persistence.Repositories;

/// <summary>
/// Commit boundary. Pre-commit domain event handlers (<c>IDomainEventHandler&lt;T&gt;</c>) run BEFORE <c>SaveChangesAsync</c>
/// so EF state mutations join the same transaction; post-commit handlers (<c>IPostCommitDomainEventHandler&lt;T&gt;</c>)
/// run ONLY AFTER the database commit succeeds (or after <c>ExecuteInTransactionAsync</c> commits).
/// </summary>
public class UnitOfWork(AppDbContext dbContext, IDomainEventDispatcher domainEventDispatcher) : IUnitOfWork
{
  private const int MaxDispatchRounds = 5;
  private readonly List<IDomainEvent> _deferredPostCommitEvents = [];

  public async Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
  {
    List<IDomainEvent> dispatchedEvents;
    int affectedRows;
    try
    {
      dispatchedEvents = await DispatchPendingEventsAsync(cancellationToken);
      affectedRows = await dbContext.SaveChangesAsync(cancellationToken);
    }
    catch (DbUpdateConcurrencyException exception) { throw new ConcurrencyConflictException(exception); }
    catch (DbUpdateException exception) when (exception.IsUniqueViolation()) { throw new UniqueViolationException(null, exception); }
    catch (DbUpdateException exception) when (exception.IsForeignKeyViolation()) { throw new ForeignKeyViolationException(exception); }

    if (dispatchedEvents.Count > 0)
    {
      if (dbContext.Database.CurrentTransaction is not null)
      {
        _deferredPostCommitEvents.AddRange(dispatchedEvents);
      }
      else
      {
        await domainEventDispatcher.DispatchPostCommitAsync(dispatchedEvents, cancellationToken);
      }
    }

    return affectedRows;
  }

  public async Task ExecuteInTransactionAsync(Func<CancellationToken, Task> action, CancellationToken cancellationToken = default)
  {
    var executionStrategy = dbContext.Database.CreateExecutionStrategy();
    List<IDomainEvent> committedEvents = [];
    await executionStrategy.ExecuteAsync(async () =>
    {
      _deferredPostCommitEvents.Clear();
      await using var transaction = await dbContext.Database.BeginTransactionAsync(cancellationToken);
      try
      {
        await action(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        committedEvents = [.. _deferredPostCommitEvents];
        _deferredPostCommitEvents.Clear();
      }
      catch
      {
        _deferredPostCommitEvents.Clear();
        throw;
      }
    });

    if (committedEvents.Count > 0)
    {
      await domainEventDispatcher.DispatchPostCommitAsync(committedEvents, cancellationToken);
    }
  }

  public void DiscardChanges()
  {
    _deferredPostCommitEvents.Clear();
    dbContext.ChangeTracker.Clear();
  }

  private async Task<List<IDomainEvent>> DispatchPendingEventsAsync(CancellationToken cancellationToken)
  {
    var dispatchedEvents = new List<IDomainEvent>();
    for (var dispatchRound = 0; dispatchRound < MaxDispatchRounds; dispatchRound++)
    {
      dbContext.ChangeTracker.DetectChanges();
      var eventHolders = dbContext.ChangeTracker.Entries<IHasDomainEvents>().Select(entityEntry => entityEntry.Entity).Where(entity => entity.DomainEvents.Count > 0).ToList();
      if (eventHolders.Count == 0) return dispatchedEvents;
      var domainEvents = eventHolders.SelectMany(eventHolder => eventHolder.DomainEvents).ToList();
      foreach (var eventHolder in eventHolders) eventHolder.ClearDomainEvents();
      dispatchedEvents.AddRange(domainEvents);
      await domainEventDispatcher.DispatchAsync(domainEvents, cancellationToken);
    }
    throw new InvalidOperationException($"Sự kiện domain chưa xử lý xong sau {MaxDispatchRounds} vòng (có thể đang lặp vô hạn).");
  }
}
