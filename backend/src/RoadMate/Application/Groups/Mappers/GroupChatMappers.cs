using RoadMate.Application.Abstractions.Storage;
using RoadMate.Application.Groups.DTOs.Responses;
using RoadMate.Domain.Common;
using RoadMate.Domain.Groups;
using RoadMate.Domain.Users;

namespace RoadMate.Application.Groups.Mappers;

public static class GroupChatMappers
{
  private const string DeletedReplyPreview = "[Tin nhắn đã bị xoá]";
  private const string DeletedSenderName = "Người dùng đã xoá";
  private const int MaxReplyPreviewLength = 80;

  public static GroupMessageDto ToChatDto(
    this GroupMessage groupMessage,
    IMediaStorage mediaStorage,
    User? fallbackSender = null,
    GroupMessage? fallbackReplyTarget = null,
    DateTimeOffset? fallbackCreatedAt = null)
  {
    var sender = groupMessage.Sender ?? fallbackSender;
    var createdAt = groupMessage.CreatedAt == default && fallbackCreatedAt.HasValue
      ? fallbackCreatedAt.Value
      : groupMessage.CreatedAt;

    if (groupMessage.IsDeleted)
    {
      return new GroupMessageDto(
        groupMessage.Id,
        groupMessage.GroupId,
        groupMessage.SenderId,
        sender?.Name ?? DeletedSenderName,
        sender?.AvatarUrl,
        EnumWire.ToWire(groupMessage.Type),
        Text: null,
        QuickType: null,
        MediaUrl: null,
        Lat: null,
        Lng: null,
        PlaceName: null,
        ReplyTo: null,
        IsDeleted: true,
        CreatedAt: createdAt);
    }

    string? mediaUrl = null;
    if (groupMessage.Type == GroupMessageType.Image &&
        !string.IsNullOrWhiteSpace(groupMessage.MediaPath) &&
        mediaStorage.CreateDownloadUrl(groupMessage.MediaPath) is { IsSuccess: true } signedUrlResult)
    {
      mediaUrl = signedUrlResult.Value.Url;
    }

    var replyTarget = groupMessage.ReplyToMessage ?? fallbackReplyTarget;
    var replyDto = replyTarget?.ToReplyDto();

    return new GroupMessageDto(
      groupMessage.Id,
      groupMessage.GroupId,
      groupMessage.SenderId,
      sender?.Name ?? DeletedSenderName,
      sender?.AvatarUrl,
      EnumWire.ToWire(groupMessage.Type),
      groupMessage.Text,
      groupMessage.QuickType,
      mediaUrl,
      groupMessage.Lat,
      groupMessage.Lng,
      groupMessage.PlaceName,
      replyDto,
      IsDeleted: false,
      CreatedAt: createdAt);
  }

  public static GroupMessageReplyDto ToReplyDto(this GroupMessage replyTarget)
  {
    var preview = replyTarget.IsDeleted
      ? DeletedReplyPreview
      : BuildReplyPreview(replyTarget);

    return new GroupMessageReplyDto(
      replyTarget.Id,
      replyTarget.Sender?.Name ?? DeletedSenderName,
      EnumWire.ToWire(replyTarget.Type),
      preview);
  }

  private static string BuildReplyPreview(GroupMessage replyTarget) => replyTarget.Type switch
  {
    GroupMessageType.Quick => replyTarget.Text ?? QuickMessages.Label(replyTarget.QuickType ?? string.Empty) ?? string.Empty,
    GroupMessageType.Text => TruncatePreview(replyTarget.Text),
    GroupMessageType.Image => string.IsNullOrWhiteSpace(replyTarget.Text) ? "[Hình ảnh]" : TruncatePreview(replyTarget.Text),
    GroupMessageType.Location => string.IsNullOrWhiteSpace(replyTarget.PlaceName) ? "[Vị trí]" : replyTarget.PlaceName,
    _ => string.Empty
  };

  private static string TruncatePreview(string? text)
  {
    if (string.IsNullOrWhiteSpace(text)) return string.Empty;
    var trimmed = text.Trim();
    return trimmed.Length <= MaxReplyPreviewLength
      ? trimmed
      : string.Concat(trimmed.AsSpan(0, MaxReplyPreviewLength - 1), "…");
  }
}
