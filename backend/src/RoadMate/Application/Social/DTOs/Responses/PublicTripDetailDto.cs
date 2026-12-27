using RoadMate.Application.Shared;
using RoadMate.Application.Trips.DTOs.Responses;

namespace RoadMate.Application.Social.DTOs.Responses;

public sealed record PublicTripDetailDto(
  Guid Id,
  string Title,
  string Visibility,
  string? ShareCaption,
  string? CoverMediaUrl,
  LocationResponse Origin,
  LocationResponse Destination,
  IReadOnlyList<WaypointResponse> Waypoints,
  string? PlannedPolyline,
  double DistanceKm,
  int EtaMinutes,
  bool AvoidHighway,
  bool AvoidToll,
  DateTime? StartTime,
  DateTime? EndTime,
  DateTime? PublishedAt,
  TripStatsResponse? Stats,
  IReadOnlyList<string> Tags,
  PublicRiderSummaryDto Owner,
  Guid? SourceTripId,
  int LikeCount,
  int CommentCount,
  int BookmarkCount,
  int CloneCount,
  bool IsLikedByMe,
  bool IsBookmarkedByMe,
  IReadOnlyList<string>? PhotoUrls = null);
