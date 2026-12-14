using RoadMate.Domain.Abstractions;
using RoadMate.Domain.Alerts;
using RoadMate.Domain.Common;

namespace RoadMate.Application.Abstractions.Messaging;

public interface IDomainEventDispatcher
{
  /// <summary>Dispatches in-transaction domain handlers before SaveChanges commits.</summary>
  Task DispatchAsync(IReadOnlyCollection<IDomainEvent> domainEvents, CancellationToken cancellationToken);

  /// <summary>Dispatches post-commit handlers after SaveChanges / transaction commit succeeds.</summary>
  Task DispatchPostCommitAsync(IReadOnlyCollection<IDomainEvent> domainEvents, CancellationToken cancellationToken);
}
