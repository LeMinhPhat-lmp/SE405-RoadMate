using RoadMate.Application.Abstractions.Messaging;
using RoadMate.Application.Abstractions.Persistence;
using RoadMate.Domain.Alerts;
using RoadMate.Domain.Events;

namespace RoadMate.Application.Handlers;

/// <summary>When a real lost-signal alert is raised, atomically mark <c>Trip.LostSignalAlertOpen = true</c> in the same transaction.</summary>
public sealed class AlertRaisedMarksTripLostSignal(ITripRepository tripRepository) : IDomainEventHandler<AlertRaised>
{
  public async Task HandleAsync(AlertRaised alertRaisedEvent, CancellationToken cancellationToken)
  {
    if (alertRaisedEvent.Type != AlertType.LostSignal || alertRaisedEvent.IsSimulated) return;
    var trip = await tripRepository.GetByIdAsync(alertRaisedEvent.TripId, shouldTrackChanges: true, cancellationToken);
    trip?.MarkLostSignalRaised(alertRaisedEvent.OccurredAt);
  }
}
