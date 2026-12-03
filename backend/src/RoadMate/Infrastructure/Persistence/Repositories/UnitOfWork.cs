using Microsoft.EntityFrameworkCore;
using RoadMate.Application.Abstractions.Messaging;
using RoadMate.Application.Abstractions.Persistence;
using RoadMate.Application.Common;
using RoadMate.Domain.Abstractions;

namespace RoadMate.Infrastructure.Persistence.Repositories;

/// <summary>
/// Commit boundary. Domain events raised by tracked aggregates are dispatched BEFORE the commit (handlers' changes join the same transaction);
/// handlers may raise new events, so dispatching repeats (bounded) until none are pending. Provider exceptions are translated to neutral ones.
/// </summary>
public class UnitOfWork(AppDbContext dbContext, IDomainEventDispatcher domainEventDispatcher) : IUnitOfWork
{
  private const int MaxDispatchRounds = 5;

  public async Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
  {
    try
    {
      await DispatchPendingEventsAsync(cancellationToken);
      return await dbContext.SaveChangesAsync(cancellationToken);
    }
    catch (DbUpdateConcurrencyException exception) { throw new ConcurrencyConflictException(exception); }
    catch (DbUpdateException exception) when (exception.IsUniqueViolation()) { throw new UniqueViolationException(null, exception); }
    catch (DbUpdateException exception) when (exception.IsForeignKeyViolation()) { throw new ForeignKeyViolationException(exception); }
  }

  public async Task ExecuteInTransactionAsync(Func<CancellationToken, Task> action, CancellationToken cancellationToken = default)
  {
    var executionStrategy = dbContext.Database.CreateExecutionStrategy();
    await executionStrategy.ExecuteAsync(async () =>
    {
      await using var transaction = await dbContext.Database.BeginTransactionAsync(cancellationToken);
      await action(cancellationToken);
      await transaction.CommitAsync(cancellationToken);
    });
  }

  public void DiscardChanges() => dbContext.ChangeTracker.Clear();

  private async Task DispatchPendingEventsAsync(CancellationToken cancellationToken)
  {
    for (var dispatchRound = 0; dispatchRound < MaxDispatchRounds; dispatchRound++)
    {
      dbContext.ChangeTracker.DetectChanges();
      var eventHolders = dbContext.ChangeTracker.Entries<IHasDomainEvents>().Select(entityEntry => entityEntry.Entity).Where(entity => entity.DomainEvents.Count > 0).ToList();
      if (eventHolders.Count == 0) return;
      var domainEvents = eventHolders.SelectMany(eventHolder => eventHolder.DomainEvents).ToList();
      foreach (var eventHolder in eventHolders) eventHolder.ClearDomainEvents();
      await domainEventDispatcher.DispatchAsync(domainEvents, cancellationToken);
    }
    throw new InvalidOperationException($"Sự kiện domain chưa xử lý xong sau {MaxDispatchRounds} vòng (có thể đang lặp vô hạn).");
  }
}
