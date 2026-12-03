using RoadMate.Application.Abstractions.Messaging;
using RoadMate.Application.Abstractions.Persistence;
using RoadMate.Application.Alerts;
using RoadMate.Domain.Alerts;
using RoadMate.Domain.Events;

namespace RoadMate.Application.Handlers;

/// <summary>Finishing a trip means the owner is safe: close every open alert of the trip (resolvedBy = user).</summary>
public sealed class TripFinishedClosesAlerts(IAlertRepository alertRepository) : IDomainEventHandler<TripFinished>
{
  public async Task HandleAsync(TripFinished tripFinishedEvent, CancellationToken cancellationToken)
  {
    foreach (var alert in await alertRepository.ListOpenByTripAsync(tripFinishedEvent.TripId, null, cancellationToken)) alert.Close(AlertStatus.Resolved, AlertResolver.User, tripFinishedEvent.OccurredAt);
  }
}
