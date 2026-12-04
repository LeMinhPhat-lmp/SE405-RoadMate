namespace RoadMate.Application.Groups.DTOs.Responses;

public sealed record MyJoinRequestResponse(
  Guid Id,
  Guid GroupId,
  string GroupName,
  string GroupStatus,
  DateTime? GroupDepartAt,
  string? GroupDestName,
  string Status,
  string? Message,
  string? BikeSnapshot,
  DateTimeOffset? ReviewedAt,
  string? RejectionReason,
  DateTimeOffset CreatedAt);
