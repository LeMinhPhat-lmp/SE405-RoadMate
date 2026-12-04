namespace RoadMate.Application.Social.DTOs.Responses;

public sealed record TripCommentDto(
  Guid Id,
  Guid TripId,
  Guid? ParentCommentId,
  PublicRiderSummaryDto Author,
  string Content,
  DateTime CreatedAt);
