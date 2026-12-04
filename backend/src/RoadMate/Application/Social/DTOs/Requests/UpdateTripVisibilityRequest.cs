namespace RoadMate.Application.Social.DTOs.Requests;

public sealed record UpdateTripVisibilityRequest(
  string Visibility,
  string? ShareCaption = null,
  string? CoverMediaPath = null,
  IReadOnlyList<string>? Tags = null);
