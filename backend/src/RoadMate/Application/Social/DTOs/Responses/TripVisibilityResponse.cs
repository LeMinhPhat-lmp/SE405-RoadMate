namespace RoadMate.Application.Social.DTOs.Responses;

public sealed record TripVisibilityResponse(
  Guid TripId,
  string Visibility,
  DateTime? PublishedAt,
  string? ShareCaption,
  string? CoverMediaPath,
  string? CoverMediaUrl,
  IReadOnlyList<string> Tags);
