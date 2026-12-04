namespace RoadMate.Application.Groups.DTOs.Responses;

public sealed record PublicRoutePreviewDto(
  string? OriginName,
  double? OriginLat,
  double? OriginLng,
  string? DestName,
  double? DestLat,
  double? DestLng,
  Guid? PlannedTripId,
  string? PlannedPolyline,
  double? DistanceKm,
  int? EtaMinutes);
