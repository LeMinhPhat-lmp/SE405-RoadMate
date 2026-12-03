using RoadMate.Application.Abstractions.Messaging;
using RoadMate.Application.Abstractions.Persistence;
using RoadMate.Application.Alerts;
using RoadMate.Domain.Alerts;
using RoadMate.Domain.Events;

namespace RoadMate.Application.Handlers;

/// <summary>The owner answered "still riding": the late-return alert is no longer valid.</summary>
public sealed class ExpectedReturnExtendedClosesLateReturn(IAlertRepository alertRepository) : IDomainEventHandler<ExpectedReturnExtended>
{
  public async Task HandleAsync(ExpectedReturnExtended expectedReturnExtendedEvent, CancellationToken cancellationToken)
  {
    foreach (var alert in await alertRepository.ListOpenByTripAsync(expectedReturnExtendedEvent.TripId, AlertType.LateReturn, cancellationToken)) alert.Close(AlertStatus.Resolved, AlertResolver.User, expectedReturnExtendedEvent.OccurredAt);
  }
}
