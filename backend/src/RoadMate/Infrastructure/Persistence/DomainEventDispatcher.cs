using RoadMate.Application.Abstractions.Messaging;
using RoadMate.Domain.Abstractions;

namespace RoadMate.Infrastructure.Persistence;

/// <summary>In-process dispatcher: resolves every <c>IDomainEventHandler&lt;T&gt;</c> registered for the event's runtime type (no MediatR).</summary>
public class DomainEventDispatcher(IServiceProvider serviceProvider) : IDomainEventDispatcher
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
}
