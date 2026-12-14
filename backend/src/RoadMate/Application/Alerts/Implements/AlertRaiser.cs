using RoadMate.Application.Abstractions.Persistence;
using RoadMate.Application.Alerts.Interfaces;
using RoadMate.Application.Common;
using RoadMate.Domain.Alerts;
using RoadMate.Domain.Common;

namespace RoadMate.Application.Alerts.Implements;

public class AlertRaiser(IAlertRepository alertRepository, IAlertPolicyResolver alertPolicyResolver, INotificationPlanner notificationPlanner, IUnitOfWork unitOfWork, AlertTiming alertTiming) : IAlertRaiser
{
  public static readonly Error ClientIdTaken = Error.Conflict("CLIENT_ID_TAKEN", "clientId đã được dùng bởi người dùng khác.");
  public static readonly Error ClientIdTripMismatch = Error.Conflict("CLIENT_ID_TRIP_MISMATCH", "clientId đã được dùng cho chuyến đi khác.");

  public async Task<Result<RaisedAlert>> RaiseAsync(RaiseAlertCommand command, DateTimeOffset currentTime, CancellationToken cancellationToken)
  {
    var existingAlert = await alertRepository.GetByClientIdAsync(command.UserId, command.ClientId.Value, cancellationToken);
    if (existingAlert is not null) return Existing(existingAlert, command.UserId, command.TripId);

    var alertTypePolicy = alertPolicyResolver.For(command.Type);
    var alert = Alert.Raise(command.TripId, command.UserId, command.ClientId, command.Type, command.At, command.Battery, command.Simulation, alertTypePolicy, alertTypePolicy.RepeatInterval(alertTiming), currentTime);
    await alertRepository.AddAsync(alert, cancellationToken);

    var planResult = PlanResult.Empty;
    if (alertTypePolicy.NotifiesContacts)
    {
      planResult = await notificationPlanner.PlanAsync(alert, NotificationKind.Initial, 0, currentTime, cancellationToken);
      alert.MarkInitialDispatched(planResult.Deliveries.Count > 0, areAllContactsAcknowledged: false);
    }

    try { await unitOfWork.SaveChangesAsync(cancellationToken); }
    catch (UniqueViolationException)
    {
      // A parallel request with the same clientId won the unique index: return the winner, send nothing twice.
      unitOfWork.DiscardChanges();
      var winningAlert = await alertRepository.GetByClientIdAsync(command.UserId, command.ClientId.Value, cancellationToken);
      return winningAlert is null ? Errors.AlertNotFound : Existing(winningAlert, command.UserId, command.TripId);
    }
    return new RaisedAlert(alert, true, planResult);
  }

  private static Result<RaisedAlert> Existing(Alert alert, Guid userId, Guid tripId)
  {
    if (alert.UserId != userId) return ClientIdTaken;
    if (alert.TripId != tripId) return ClientIdTripMismatch;
    return new RaisedAlert(alert, false, PlanResult.Empty);
  }
}
