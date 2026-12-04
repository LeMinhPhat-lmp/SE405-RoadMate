namespace RoadMate.Application.Social.DTOs.Responses;

public sealed record PublicRiderSummaryDto(
  Guid Id,
  string Name,
  string? AvatarUrl,
  string? VehicleType);
