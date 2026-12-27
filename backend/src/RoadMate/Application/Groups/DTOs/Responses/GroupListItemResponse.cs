namespace RoadMate.Application.Groups.DTOs.Responses;

public record GroupListItemResponse(Guid Id, string Name, string Status, string MyRole, int MemberCount, DateTime? DepartAt,
  MessagePreview? LastMessage = null);

public record MessagePreview(Guid Id, Guid SenderId, string SenderName, string Text, DateTimeOffset CreatedAt);
