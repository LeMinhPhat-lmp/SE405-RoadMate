namespace RoadMate.Application.Groups.DTOs.Responses;

public sealed record PublicLeaderCardDto(
  Guid Id,
  string Name,
  string? AvatarUrl,
  string? VehicleType);
