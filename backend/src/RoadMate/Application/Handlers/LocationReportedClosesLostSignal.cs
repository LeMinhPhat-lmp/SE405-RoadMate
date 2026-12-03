using RoadMate.Application.Abstractions.Messaging;
using RoadMate.Application.Abstractions.Persistence;
using RoadMate.Application.Alerts;
using RoadMate.Domain.Alerts;
using RoadMate.Domain.Events;

namespace RoadMate.Application.Handlers;

/// <summary>Data arrived again: auto-close open lost-signal alerts (resolvedBy = system) and clear the trip flag.</summary>
public sealed class LocationReportedClosesLostSignal(IAlertRepository alertRepository, ITripRepository tripRepository) : IDomainEventHandler<LocationReported>
{
  public async Task HandleAsync(LocationReported locationReportedEvent, CancellationToken cancellationToken)
  {
    if (!locationReportedEvent.ClearsLostSignal) return;
    foreach (var alert in await alertRepository.ListOpenByTripAsync(locationReportedEvent.TripId, AlertType.LostSignal, cancellationToken)) alert.Close(AlertStatus.Resolved, AlertResolver.System, locationReportedEvent.OccurredAt);
    (await tripRepository.GetByIdAsync(locationReportedEvent.TripId, shouldTrackChanges: true, cancellationToken))?.MarkSignalRestored();
  }
}
