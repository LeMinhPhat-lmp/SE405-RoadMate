namespace RoadMate.Application.Groups.DTOs.Requests;

public record UpdateGroupSettingsRequest(
  string? Visibility = null,
  string? Description = null,
  string? CoverMediaPath = null,
  string? OriginName = null,
  double? OriginLat = null,
  double? OriginLng = null,
  string? DestName = null,
  double? DestLat = null,
  double? DestLng = null,
  Guid? PlannedTripId = null,
  int? MaxMembers = null,
  string? Pace = null,
  int? MinBikeCc = null,
  bool? RequiresApproval = null,
  IReadOnlyList<string>? Tags = null);
