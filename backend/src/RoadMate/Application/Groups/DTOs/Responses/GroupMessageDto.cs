namespace RoadMate.Application.Groups.DTOs.Responses;

public sealed record GroupMessageReplyDto(
  Guid Id,
  string SenderName,
  string Type,
  string Preview);

public sealed record GroupMessageDto(
  Guid Id,
  Guid GroupId,
  Guid SenderId,
  string SenderName,
  string? SenderAvatarUrl,
  string Type,
  string? Text,
  string? QuickType,
  string? MediaUrl,
  double? Lat,
  double? Lng,
  string? PlaceName,
  GroupMessageReplyDto? ReplyTo,
  bool IsDeleted,
  DateTimeOffset CreatedAt);

public sealed record SendGroupMessageOutcome(
  GroupMessageDto Message,
  bool IsDuplicate);
