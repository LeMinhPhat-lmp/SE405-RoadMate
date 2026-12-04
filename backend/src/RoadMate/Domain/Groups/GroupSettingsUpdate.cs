namespace RoadMate.Domain.Groups;

public sealed record GroupSettingsUpdate(
  GroupVisibility? Visibility = null,
  string? Description = null,
  string? CoverMediaPath = null,
  string? OriginName = null,
  double? OriginLatitude = null,
  double? OriginLongitude = null,
  string? DestName = null,
  double? DestLatitude = null,
  double? DestLongitude = null,
  Guid? PlannedTripId = null,
  int? MaxMembers = null,
  RidePace? Pace = null,
  int? MinBikeCc = null,
  bool? RequiresApproval = null,
  string? TagsCsv = null,
  bool HasTags = false);
