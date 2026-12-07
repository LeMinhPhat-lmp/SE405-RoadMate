namespace RoadMate.Application.Accounts.DTOs.Responses;

public sealed record UserProfileStatsDto(
  int PublicTripCount,
  double TotalPublicDistanceKm,
  int TotalLikesReceived,
  int TotalClonesReceived);

public sealed record UserProfileResponse(
  Guid Id,
  string Name,
  string? AvatarUrl,
  string? VehicleType,
  DateTimeOffset JoinedAt,
  UserProfileStatsDto Stats,
  bool IsSelf);
