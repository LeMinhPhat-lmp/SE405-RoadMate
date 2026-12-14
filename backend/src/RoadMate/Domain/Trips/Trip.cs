using RoadMate.Domain.Abstractions;
using RoadMate.Domain.Common;
using RoadMate.Domain.Events;
using RoadMate.Domain.Groups;
using RoadMate.Domain.Users;
using RoadMate.Domain.ValueObjects;

namespace RoadMate.Domain.Trips;

/// <summary>Trip aggregate. State machine Draft → Active → Finished; every rule lives here, services only orchestrate.</summary>
public sealed partial class Trip : FullAuditedEntity, IAggregateRoot
{
  private readonly List<TripWaypoint> _waypoints = [];
  private readonly List<TripAlertRecipient> _recipients = [];

  private Trip() { }

  public Guid OwnerId { get; private set; }
  public Guid? GroupId { get; private set; }
  public string Title { get; private set; } = "";
  public TripStatus Status { get; private set; }
  public string OriginName { get; private set; } = "";
  public double OriginLat { get; private set; }
  public double OriginLng { get; private set; }
  public string DestName { get; private set; } = "";
  public double DestLat { get; private set; }
  public double DestLng { get; private set; }
  public string? PlannedPolyline { get; private set; }
  public double DistanceKm { get; private set; }
  public int EtaMinutes { get; private set; }
  public bool AvoidHighway { get; private set; }
  public bool AvoidToll { get; private set; }
  public DateTimeOffset? StartTime { get; private set; }
  public DateTimeOffset? EndTime { get; private set; }
  public DateTimeOffset? ExpectedReturnTime { get; private set; }
  public int? IdleMinutes { get; private set; }
  public CrashSensitivity? CrashSensitivity { get; private set; }
  public bool LiveShare { get; private set; }
  public string? TrackingToken { get; private set; }
  public DateTimeOffset? TrackingExpiresAt { get; private set; }
  public DateTimeOffset? RestUntil { get; private set; }
  public DateTimeOffset? LateReturnRemindedAt { get; private set; }
  /// <summary>True while an open lostSignal alert exists, so heartbeats need no query to know whether to close it.</summary>
  public bool LostSignalAlertOpen { get; private set; }

  public User? Owner { get; private set; }
  public Group? Group { get; private set; }
  public TripLive? Live { get; private set; }
  public TripStats? Stats { get; private set; }
  public IReadOnlyCollection<TripWaypoint> Waypoints => _waypoints.AsReadOnly();
  public IReadOnlyCollection<TripAlertRecipient> Recipients => _recipients.AsReadOnly();

  public static Result<Trip> Create(Guid ownerId, TripDetails details, IReadOnlyList<WaypointSpec> waypointSpecs, IReadOnlyCollection<Guid> recipientContactIds)
  {
    var trip = new Trip
    {
      Id = Guid.NewGuid(),
      OwnerId = ownerId,
      Status = TripStatus.Draft
    };
    var detailsUpdateResult = trip.UpdateDetails(details);
    if (!detailsUpdateResult.IsSuccess) return detailsUpdateResult.Error;
    var waypointsUpdateResult = trip.ReplaceWaypoints(waypointSpecs);
    if (waypointsUpdateResult.IsFailure) return waypointsUpdateResult.Error;
    trip.SetRecipients(recipientContactIds);
    return trip;
  }

  public Result UpdateDetails(TripDetails details)
  {
    if (Status > TripStatus.Draft) return Errors.TripNotDraft;
    Title = details.Title.Trim();
    OriginName = details.OriginName;
    OriginLat = details.Origin.Lat;
    OriginLng = details.Origin.Lng;
    DestName = details.DestName;
    DestLat = details.Destination.Lat;
    DestLng = details.Destination.Lng;
    PlannedPolyline = details.PlannedPolyline;
    DistanceKm = details.DistanceKm;
    EtaMinutes = details.EtaMinutes;
    AvoidHighway = details.AvoidHighway;
    AvoidToll = details.AvoidToll;
    ExpectedReturnTime = details.ExpectedReturnTime;
    IdleMinutes = details.IdleMinutes;
    CrashSensitivity = details.CrashSensitivity;
    LiveShare = details.LiveShare;
    return Result.Success();
  }

  public Result ReplaceWaypoints(IReadOnlyList<WaypointSpec> waypointSpecs)
  {
    if (Status > TripStatus.Draft) return Errors.TripNotDraft;
    if (waypointSpecs.Count > Errors.MaxWaypoints) return Errors.TooManyWaypoints;
    _waypoints.Clear();
    for (int waypointIndex = 0; waypointIndex < waypointSpecs.Count; waypointIndex++)
    {
      _waypoints.Add(TripWaypoint.Create(Id, waypointIndex, waypointSpecs[waypointIndex]));
    }
    return Result.Success();
  }

  public void SetRecipients(IReadOnlyCollection<Guid> contactIds)
  {
    _recipients.RemoveAll(recipient => !contactIds.Contains(recipient.ContactId));
    foreach (var contactId in contactIds.Distinct().Where(contactId => !_recipients.Any(recipient => recipient.ContactId == contactId)))
    {
      _recipients.Add(TripAlertRecipient.Create(Id, contactId));
    }
  }

  public void SetRoute(string polyline, double? distanceKilometers, int? estimatedArrivalMinutes)
  {
    PlannedPolyline = polyline;
    if (distanceKilometers.HasValue) DistanceKm = distanceKilometers.Value;
    if (estimatedArrivalMinutes.HasValue) EtaMinutes = estimatedArrivalMinutes.Value;
  }

  public Result Start(DateTimeOffset startedAt, DateTimeOffset? expectedReturnTime = null, bool? isLiveShareEnabled = null)
  {
    if (Status > TripStatus.Draft) return Errors.TripNotDraft;
    var effectiveReturnTime = expectedReturnTime ?? ExpectedReturnTime;
    if (effectiveReturnTime.HasValue && effectiveReturnTime.Value <= startedAt) return Errors.InvalidReturnTime;
    if (expectedReturnTime.HasValue) ExpectedReturnTime = expectedReturnTime.Value;
    if (isLiveShareEnabled.HasValue) LiveShare = isLiveShareEnabled.Value;
    Status = TripStatus.Active;
    StartTime = startedAt;
    if (LiveShare)
    {
      if (TrackingToken == null) TrackingToken = TokenGenerator.NewToken();
      TrackingExpiresAt = null;
    }
    return Result.Success();
  }

  public Result Finish(DateTimeOffset finishedAt, TimeSpan trackingLinkGracePeriod = default, TripStatisticsValues? statisticsValues = null)
  {
    if (Status != TripStatus.Active) return Errors.TripNotActive;
    Status = TripStatus.Finished;
    EndTime = finishedAt;
    RestUntil = null;
    LateReturnRemindedAt = null;
    if (TrackingToken != null)
    {
      TrackingExpiresAt = finishedAt + trackingLinkGracePeriod;
    }
    if (statisticsValues != null)
    {
      SetStats(statisticsValues);
    }
    AddEvent(new TripFinished(Id, OwnerId, finishedAt));
    return Result.Success();
  }

  public void SetStats(TripStatisticsValues statisticsValues)
  {
    if (Stats == null)
    {
      Stats = TripStats.CreateFor(Id);
    }
    Stats.Set(statisticsValues);
  }

  public Result SetRest(int restDurationMinutes, DateTimeOffset currentTime)
  {
    if (Status != TripStatus.Active) return Errors.TripNotActive;
    if (restDurationMinutes < 5 || restDurationMinutes > 480) return Errors.InvalidRest;
    RestUntil = currentTime.AddMinutes(restDurationMinutes);
    return Result.Success();
  }

  public Result ClearRest()
  {
    if (Status != TripStatus.Active) return Errors.TripNotActive;
    RestUntil = null;
    return Result.Success();
  }

  public Result ExtendExpectedReturn(DateTimeOffset newExpectedReturnTime, DateTimeOffset currentTime)
  {
    if (Status != TripStatus.Active) return Errors.TripNotActive;
    if (newExpectedReturnTime <= currentTime) return Errors.InvalidReturnTime;
    ExpectedReturnTime = newExpectedReturnTime;
    LateReturnRemindedAt = null;
    AddEvent(new ExpectedReturnExtended(Id, OwnerId, currentTime));
    return Result.Success();
  }

  public void MarkLateReturnReminded(DateTimeOffset remindedAt)
  {
    LateReturnRemindedAt = remindedAt;
  }

  public Result RotateTrackingToken()
  {
    if (Status == TripStatus.Finished) return Errors.TripFinished;
    TrackingToken = TokenGenerator.NewToken();
    TrackingExpiresAt = null;
    LiveShare = true;
    return Result.Success();
  }

  public void DisableTracking() { TrackingToken = null; TrackingExpiresAt = null; LiveShare = false; }

  public Result AttachGroup(Guid groupId)
  {
    if (Status == TripStatus.Finished) return Errors.TripFinished;
    GroupId = groupId;
    return Result.Success();
  }

  public Result DetachGroup()
  {
    if (Status == TripStatus.Finished) return Errors.TripFinished;
    GroupId = null;
    return Result.Success();
  }

  public void ForceDetachGroup() => GroupId = null;

  public bool ApplyLivePosition(GeoPoint location, double? speed, int? batteryLevel, bool isNetworkAvailable, DateTimeOffset reportedAt, DateTimeOffset receivedAt)
  {
    if (Live == null) Live = TripLive.CreateFor(Id);
    if (Live.ReportedAt != default && reportedAt < Live.ReportedAt)
    {
      Live.Refresh(receivedAt);
      if (LostSignalAlertOpen) ReportLocation(location, batteryLevel, receivedAt, positionAdvanced: false);
      return false;
    }
    Live.Apply(location.Lat, location.Lng, speed, batteryLevel, isNetworkAvailable, reportedAt, receivedAt);
    ReportLocation(location, batteryLevel, receivedAt, positionAdvanced: true);
    return true;
  }

  public void ReportLocation(GeoPoint location, int? batteryLevel, DateTimeOffset reportedAt, bool positionAdvanced = true) =>
    AddEvent(new LocationReported(Id, OwnerId, GroupId, location, batteryLevel, LostSignalAlertOpen, reportedAt, positionAdvanced));

  public void MarkLostSignalRaised(DateTimeOffset raisedAt)
  {
    LostSignalAlertOpen = true;
    AddEvent(new LostSignalRaised(Id, raisedAt));
  }

  public void MarkSignalRestored() => LostSignalAlertOpen = false;
}
