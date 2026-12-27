namespace RoadMate.Application.Social.DTOs.Responses;

public sealed record PublicTripCardDto(
  Guid Id,
  string Title,
  string? ShareCaption,
  string? CoverMediaUrl,
  string OriginName,
  string DestName,
  double DistanceKm,
  int EtaMinutes,
  DateTime? PublishedAt,
  DateTime? StartTime,
  DateTime? EndTime,
  IReadOnlyList<string> Tags,
  PublicRiderSummaryDto Owner,
  int LikeCount,
  int CommentCount,
  int BookmarkCount,
  int CloneCount,
  bool IsLikedByMe,
  bool IsBookmarkedByMe,
  IReadOnlyList<string>? PhotoUrls = null,
  string? PlannedPolyline = null);
