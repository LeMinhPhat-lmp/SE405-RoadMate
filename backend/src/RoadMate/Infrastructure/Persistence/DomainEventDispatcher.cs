using Microsoft.Extensions.Logging;
using RoadMate.Application.Abstractions.Messaging;
using RoadMate.Domain.Abstractions;

namespace RoadMate.Infrastructure.Persistence;

/// <summary>
/// In-process dispatcher: resolves every <c>IDomainEventHandler&lt;T&gt;</c> (pre-commit, in-transaction)
/// and <c>IPostCommitDomainEventHandler&lt;T&gt;</c> (post-commit external side effects) for each event's runtime type.
/// </summary>
public class DomainEventDispatcher(IServiceProvider serviceProvider, ILogger<DomainEventDispatcher> logger) : IDomainEventDispatcher
{
  public async Task DispatchAsync(IReadOnlyCollection<IDomainEvent> domainEvents, CancellationToken cancellationToken)
  {
    foreach (var domainEvent in domainEvents)
    {
      var handlerType = typeof(IDomainEventHandler<>).MakeGenericType(domainEvent.GetType());
      var handleMethod = handlerType.GetMethod(nameof(IDomainEventHandler<IDomainEvent>.HandleAsync))!;
      foreach (var eventHandler in serviceProvider.GetServices(handlerType))
        await (Task)handleMethod.Invoke(eventHandler, [domainEvent, cancellationToken])!;
    }
  }

  public async Task DispatchPostCommitAsync(IReadOnlyCollection<IDomainEvent> domainEvents, CancellationToken cancellationToken)
  {
    foreach (var domainEvent in domainEvents)
    {
      var handlerType = typeof(IPostCommitDomainEventHandler<>).MakeGenericType(domainEvent.GetType());
      var handleMethod = handlerType.GetMethod(nameof(IPostCommitDomainEventHandler<IDomainEvent>.HandleAfterCommitAsync))!;
      foreach (var eventHandler in serviceProvider.GetServices(handlerType))
      {
        try
        {
          await (Task)handleMethod.Invoke(eventHandler, [domainEvent, cancellationToken])!;
        }
        catch (Exception exception) when (exception is not OperationCanceledException || !cancellationToken.IsCancellationRequested)
        {
          logger.LogError(exception, "Post-commit handler {HandlerType} lỗi khi xử lý sự kiện {EventType}", eventHandler?.GetType().Name, domainEvent.GetType().Name);
        }
      }
    }
  }
}
