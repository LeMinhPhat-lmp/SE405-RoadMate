using RoadMate.Domain.Abstractions;

namespace RoadMate.Application.Abstractions.Messaging;

/// <summary>
/// Runs AFTER the database commit succeeds. Use for external side effects (push notifications, SignalR kicks/broadcasts,
/// or out-of-transaction SQL updates) so rolled-back or failed commits never leak phantom side effects.
/// </summary>
public interface IPostCommitDomainEventHandler<in TEvent> where TEvent : IDomainEvent
{
  Task HandleAfterCommitAsync(TEvent domainEvent, CancellationToken cancellationToken);
}
