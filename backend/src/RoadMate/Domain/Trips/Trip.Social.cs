using RoadMate.Domain.Common;
using RoadMate.Domain.Social;
using RoadMate.Domain.ValueObjects;

namespace RoadMate.Domain.Trips;

public sealed partial class Trip
{
  public const int MaxTitleLength = 200;
  public const int MaxShareCaptionLength = 2000;
  public const int MaxCoverMediaPathLength = 512;

  public TripVisibility Visibility { get; private set; } = TripVisibility.Private;
  public DateTimeOffset? PublishedAt { get; private set; }
  public string? ShareCaption { get; private set; }
  public string? CoverMediaPath { get; private set; }
  public string? TagsCsv { get; private set; }
  public Guid? SourceTripId { get; private set; }
  public int LikeCount { get; private set; }
  public int CommentCount { get; private set; }
  public int BookmarkCount { get; private set; }
  public int CloneCount { get; private set; }

  public Result UpdateVisibility(
    TripVisibility visibility,
    string? shareCaption,
    string? coverMediaPath,
    string? tagsCsv,
    DateTimeOffset currentTime)
  {
    if (visibility != TripVisibility.Private)
    {
      if (Status == TripStatus.Active) return TripSocialErrors.CannotPublishActive;
      if (Status != TripStatus.Finished) return TripSocialErrors.TripNotFinished;
    }

    var normalizedCaption = NormalizeOptionalText(shareCaption);
    if (normalizedCaption is { Length: > MaxShareCaptionLength }) return TripSocialErrors.ShareCaptionTooLong;

    var normalizedCoverPath = NormalizeOptionalText(coverMediaPath);
    if (normalizedCoverPath is { Length: > MaxCoverMediaPathLength }) return TripSocialErrors.CoverMediaPathTooLong;

    var normalizedTagsCsv = NormalizeOptionalText(tagsCsv);
    if (normalizedTagsCsv is { Length: > TripTags.MaxTagsCsvLength }) return TripSocialErrors.TagsTooLong;

    Visibility = visibility;
    ShareCaption = normalizedCaption;
    CoverMediaPath = normalizedCoverPath;
    TagsCsv = normalizedTagsCsv;

    if (visibility != TripVisibility.Private && PublishedAt is null)
    {
      PublishedAt = currentTime;
    }

    Touch(currentTime);
    return Result.Success();
  }

  public Trip CloneFor(Guid newOwnerId, string? customTitle = null)
  {
    var resolvedTitle = string.IsNullOrWhiteSpace(customTitle) ? Title : customTitle.Trim();
    if (resolvedTitle.Length > MaxTitleLength) resolvedTitle = resolvedTitle[..MaxTitleLength];

    var clonedTrip = new Trip
    {
      Id = Guid.NewGuid(),
      OwnerId = newOwnerId,
      Status = TripStatus.Draft,
      Visibility = TripVisibility.Private,
      SourceTripId = Id,
      Title = resolvedTitle,
      OriginName = OriginName,
      OriginLat = OriginLat,
      OriginLng = OriginLng,
      DestName = DestName,
      DestLat = DestLat,
      DestLng = DestLng,
      PlannedPolyline = PlannedPolyline,
      DistanceKm = DistanceKm,
      EtaMinutes = EtaMinutes,
      AvoidHighway = AvoidHighway,
      AvoidToll = AvoidToll,
      ExpectedReturnTime = null,
      IdleMinutes = null,
      CrashSensitivity = null,
      LiveShare = false,
      TrackingToken = null,
      TrackingExpiresAt = null,
      GroupId = null,
      Stats = null,
      Live = null,
      StartTime = null,
      EndTime = null,
      RestUntil = null,
      LateReturnRemindedAt = null,
      LostSignalAlertOpen = false,
      PublishedAt = null,
      ShareCaption = null,
      CoverMediaPath = null,
      TagsCsv = null,
      LikeCount = 0,
      CommentCount = 0,
      BookmarkCount = 0,
      CloneCount = 0
    };

    var orderedWaypoints = _waypoints.OrderBy(waypoint => waypoint.Seq).ToList();
    for (var waypointIndex = 0; waypointIndex < orderedWaypoints.Count; waypointIndex++)
    {
      var sourceWaypoint = orderedWaypoints[waypointIndex];
      var waypointSpec = new WaypointSpec(
        sourceWaypoint.Name,
        GeoPoint.Create(sourceWaypoint.Lat, sourceWaypoint.Lng).Value,
        sourceWaypoint.PlannedStayMin);
      clonedTrip._waypoints.Add(TripWaypoint.Create(clonedTrip.Id, waypointIndex, waypointSpec));
    }

    return clonedTrip;
  }

  private static string? NormalizeOptionalText(string? value) =>
    string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
