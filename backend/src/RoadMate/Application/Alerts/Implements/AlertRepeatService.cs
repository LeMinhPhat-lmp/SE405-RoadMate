using Microsoft.Extensions.Options;
using RoadMate.Application.Abstractions.Messaging;
using RoadMate.Application.Abstractions.Persistence;
using RoadMate.Application.Alerts.Interfaces;
using RoadMate.Application.Common;
using RoadMate.Domain.Alerts;
using RoadMate.Domain.Trips;

namespace RoadMate.Application.Alerts.Implements;

public class AlertRepeatService(IAlertRepository alertRepository, ITripRepository tripRepository, INotificationPlanner notificationPlanner, IAlertPolicyResolver alertPolicyResolver,
  IUnitOfWork unitOfWork, IOptions<AlertOptions> alertOptions, TimeProvider timeProvider) : IAlertRepeatService
{
  public async Task RepeatAsync(Guid alertId, CancellationToken cancellationToken)
  {
    for (var attempt = 1; ; attempt++)
    {
      try
      {
        var alert = await alertRepository.GetByIdAsync(alertId, shouldTrackChanges: true, cancellationToken);
        if (alert is null || !alert.IsOpen) return;
        var settings = alertOptions.Value; var currentTime = timeProvider.GetUtcNow();
        var trip = await tripRepository.GetByIdAsync(alert.TripId, cancellationToken: cancellationToken);
        var isTripFinished = trip is null || trip.Status == TripStatus.Finished;
        var areAllRecipientsAcknowledged = !isTripFinished && await notificationPlanner.AllRecipientsAckedAsync(alert, cancellationToken);
        var repeatInterval = alertPolicyResolver.For(alert.Type).RepeatInterval(settings.Timing);

        var repeatDecision = alert.PlanRepeat(currentTime, repeatInterval, settings.MaxRepeats, areAllRecipientsAcknowledged, isTripFinished);
        if (repeatDecision == RepeatDecision.Send) await notificationPlanner.PlanAsync(alert, NotificationKind.Repeat, alert.RepeatCount, currentTime, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);   // AlertClosed (finished trip) → handler plans the "safe" notice in the same transaction
        return;
      }
      catch (ConcurrencyConflictException) when (attempt < 3)
      {
        unitOfWork.DiscardChanges();
      }
    }
  }
}
