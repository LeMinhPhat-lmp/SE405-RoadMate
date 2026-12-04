namespace RoadMate.Application.Social.DTOs.Requests;

public sealed record CreateTripCommentRequest(string Content, Guid? ParentCommentId = null);
