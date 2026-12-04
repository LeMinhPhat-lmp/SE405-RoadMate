namespace RoadMate.Application.Groups.DTOs.Responses;

public sealed record GroupJoinRequestResponse(
  Guid Id,
  Guid GroupId,
  Guid ApplicantId,
  string ApplicantName,
  string? ApplicantAvatarUrl,
  string? ApplicantVehicleType,
  string Status,
  string? Message,
  string? BikeSnapshot,
  Guid? ReviewedByUserId,
  DateTimeOffset? ReviewedAt,
  string? RejectionReason,
  DateTimeOffset CreatedAt);
