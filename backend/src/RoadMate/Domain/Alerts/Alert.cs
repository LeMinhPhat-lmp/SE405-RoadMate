using RoadMate.Domain.Abstractions;
using RoadMate.Domain.Common;
using RoadMate.Domain.Events;
using RoadMate.Domain.Trips;
using RoadMate.Domain.Users;
using RoadMate.Domain.ValueObjects;

namespace RoadMate.Domain.Alerts;

/// <summary>Auditable but NOT soft-deletable: an alert is evidence and must never be hidden or removed.</summary>
public sealed class Alert : AuditableEntity, IAggregateRoot
{
  private readonly List<NotificationDelivery> _deliveries = [];
  private readonly List<AlertAck> _acknowledgments = [];

  private Alert() { }

  public Guid TripId { get; private set; }
  public Guid UserId { get; private set; }
  public string ClientId { get; private set; } = default!;
  public AlertType Type { get; private set; }
  public AlertStatus Status { get; private set; }
  public double Lat { get; private set; }
  public double Lng { get; private set; }
  public int? Battery { get; private set; }
  public int RepeatCount { get; private set; }
  public DateTimeOffset? NextRepeatAt { get; private set; }
  public DateTimeOffset? ResolvedAt { get; private set; }
  public AlertResolver? ResolvedBy { get; private set; }
  public SimulationMode? Simulation { get; private set; }
  /// <summary>Decided at raise time from the type policy; used to decide whether closing must notify contacts.</summary>
  public bool NotifiesContacts { get; private set; }
  public string? LockedBy { get; private set; }
  public DateTimeOffset? LockedUntil { get; private set; }

  public Trip? Trip { get; private set; }
  public User? User { get; private set; }
  public IReadOnlyCollection<NotificationDelivery> Deliveries => _deliveries;
  public IReadOnlyCollection<AlertAck> Acks => _acknowledgments;

  public GeoPoint Location => GeoPoint.FromTrusted(Lat, Lng);
  public bool IsOpen => Status is AlertStatus.Pending or AlertStatus.Sent;

  /// <summary>New alert: Pending, RepeatCount 0, first repeat at now+interval when the policy notifies contacts and repeats.</summary>
  public static Alert Raise(Guid tripId, Guid userId, ClientRequestId clientRequestId, AlertType alertType, GeoPoint location, int? batteryLevel,
    SimulationMode? simulationMode, IAlertTypePolicy alertTypePolicy, TimeSpan? repeatInterval, DateTimeOffset occurredAt)
  {
    var alert = new Alert
    {
      Id = Guid.NewGuid(),
      TripId = tripId,
      UserId = userId,
      ClientId = clientRequestId.Value,
      Type = alertType,
      Status = AlertStatus.Pending,
      Lat = location.Lat,
      Lng = location.Lng,
      Battery = batteryLevel,
      Simulation = simulationMode,
      NotifiesContacts = alertTypePolicy.NotifiesContacts,
      NextRepeatAt = alertTypePolicy.NotifiesContacts && repeatInterval is { } interval ? occurredAt + interval : null
    };
    alert.AddEvent(new AlertRaised(alert.Id, tripId, occurredAt, alertType, simulationMode is not null));
    return alert;
  }

  public Result UpdateLocation(GeoPoint location, int? batteryLevel)
  {
    if (!IsOpen) return Errors.AlertClosed;
    Lat = location.Lat; Lng = location.Lng; Battery = batteryLevel ?? Battery;
    return Result.Success();
  }

  public Result Close(AlertStatus targetStatus, AlertResolver resolvedBy, DateTimeOffset resolvedAt)
  {
    if (targetStatus is not (AlertStatus.Cancelled or AlertStatus.Resolved)) return Errors.InvalidStatus;
    if (Status == targetStatus) return Result.Success();                         // idempotent: no event, ResolvedAt unchanged
    if (!IsOpen) return Error.Conflict(Errors.AlertClosed.Code, $"Cảnh báo đã ở trạng thái {EnumWire.ToWire(Status)}.");

    var wasNotified = RepeatCount > 0 && NotifiesContacts;
    Status = targetStatus; ResolvedAt = resolvedAt; ResolvedBy = resolvedBy; NextRepeatAt = null; LockedBy = null; LockedUntil = null;
    AddEvent(new AlertClosed(Id, TripId, UserId, Type, targetStatus, resolvedBy, wasNotified, resolvedAt));
    return Result.Success();
  }

  /// <summary>Pending → Sent (first successful delivery). No-op otherwise.</summary>
  public void MarkDelivered(DateTimeOffset deliveredAt)
  {
    if (Status == AlertStatus.Pending) Status = AlertStatus.Sent;
  }

  /// <summary>Decides what the repeat scheduler must do and applies the state change (no sending here).</summary>
  public RepeatDecision PlanRepeat(DateTimeOffset currentTime, TimeSpan? repeatInterval, int maximumRepeats, bool areAllContactsAcknowledged, bool tripFinished)
  {
    LockedBy = null;
    LockedUntil = null;
    if (!IsOpen) return RepeatDecision.Stop;
    if (tripFinished)
    {
      Close(AlertStatus.Resolved, AlertResolver.System, currentTime);
      return RepeatDecision.Closed;
    }
    if (areAllContactsAcknowledged || RepeatCount >= maximumRepeats)
    {
      NextRepeatAt = null;
      return RepeatDecision.Stop;
    }
    RepeatCount++;
    NextRepeatAt = repeatInterval is null ? null : currentTime + repeatInterval;
    return RepeatDecision.Send;
  }

  /// <summary>Counts the initial send: RepeatCount = 1 and (when nobody can be notified) no more repeats.</summary>
  public void MarkInitialDispatched(bool hasRecipients, bool areAllContactsAcknowledged)
  {
    RepeatCount = 1;
    if (!hasRecipients || areAllContactsAcknowledged) NextRepeatAt = null;
  }

  /// <summary>Postpone the next repeat (a failing alert must not be retried in a hot loop).</summary>
  public void PostponeRepeat(DateTimeOffset nextRepeatAt)
  {
    LockedBy = null;
    LockedUntil = null;
    if (IsOpen) NextRepeatAt = nextRepeatAt;
  }
}
