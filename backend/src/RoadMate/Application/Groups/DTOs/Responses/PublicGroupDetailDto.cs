namespace RoadMate.Application.Groups.DTOs.Responses;

public sealed record PublicGroupDetailDto(
  Guid Id,
  string Name,
  string Status,
  string? Description,
  string? CoverMediaUrl,
  DateTime? DepartAt,
  string Pace,
  int? MinBikeCc,
  bool RequiresApproval,
  int MemberCount,
  int MaxMembers,
  int SlotsLeft,
  IReadOnlyList<string> Tags,
  PublicLeaderCardDto Leader,
  PublicRoutePreviewDto RoutePreview,
  string CallerJoinStatus,
  Guid? CallerPendingRequestId);
