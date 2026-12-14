using RoadMate.Application.Abstractions.Messaging;
using RoadMate.Application.Abstractions.Persistence;
using RoadMate.Domain.Alerts;
using RoadMate.Domain.Events;

namespace RoadMate.Application.Handlers;

/// <summary>When a lost-signal alert is closed (manually or by system), clear <c>Trip.LostSignalAlertOpen</c> if no other open lost-signal alert remains.</summary>
public sealed class AlertClosedClearsLostSignal(IAlertRepository alertRepository, ITripRepository tripRepository) : IDomainEventHandler<AlertClosed>
{
  public async Task HandleAsync(AlertClosed alertClosedEvent, CancellationToken cancellationToken)
  {
    if (alertClosedEvent.Type != AlertType.LostSignal) return;
    var openLostSignalAlerts = await alertRepository.ListOpenByTripAsync(alertClosedEvent.TripId, AlertType.LostSignal, cancellationToken);
    if (openLostSignalAlerts.Any(alert => alert.Id != alertClosedEvent.AlertId && alert.IsOpen)) return;
    var trip = await tripRepository.GetByIdAsync(alertClosedEvent.TripId, shouldTrackChanges: true, cancellationToken);
    trip?.MarkSignalRestored();
  }
}
