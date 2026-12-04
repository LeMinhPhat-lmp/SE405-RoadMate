namespace RoadMate.Application.Groups.DTOs.Responses;

public sealed record PublicGroupSummaryDto(
  Guid Id,
  string Name,
  string? Description,
  string? CoverMediaUrl,
  string? OriginName,
  double? OriginLat,
  double? OriginLng,
  string? DestName,
  double? DestLat,
  double? DestLng,
  DateTime? DepartAt,
  string Pace,
  int? MinBikeCc,
  bool RequiresApproval,
  int MemberCount,
  int MaxMembers,
  int SlotsLeft,
  IReadOnlyList<string> Tags,
  PublicLeaderCardDto Leader);
