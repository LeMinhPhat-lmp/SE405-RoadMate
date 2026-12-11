using Microsoft.Extensions.Options;
using RoadMate.Application.Abstractions.Messaging;
using RoadMate.Application.Abstractions.Storage;
using RoadMate.Application.Groups.DTOs.Responses;
using RoadMate.Application.Groups.Interfaces;
using RoadMate.Application.Groups.Mappers;
using RoadMate.Application.Journal;
using RoadMate.Domain.Common;
using RoadMate.Domain.Groups;

namespace RoadMate.Application.Groups.Implements;

public sealed class GroupMessageDispatcher(
  IMediaStorage mediaStorage,
  IGroupChatBroadcaster groupChatBroadcaster,
  IPushNotifier pushNotifier,
  IOptions<StorageOptions> storageOptions,
  TimeProvider timeProvider) : IGroupMessageDispatcher
{
  private const int MaxPushPreviewLength = 120;

  public async Task<Result> VerifyImageUploadedAsync(string mediaPath, CancellationToken cancellationToken = default)
  {
    if (!storageOptions.Value.VerifyOnCreate) return Result.Success();

    var storedObjectResult = await mediaStorage.GetObjectAsync(mediaPath, cancellationToken);
    if (storedObjectResult.IsFailure) return storedObjectResult.Error;

    if (storedObjectResult.Value.SizeBytes <= 0 || storedObjectResult.Value.SizeBytes > GroupChatMediaService.MaxChatImageBytes)
    {
      await mediaStorage.DeleteObjectAsync(mediaPath, cancellationToken);
      return Error.Validation("FILE_TOO_LARGE", "File đã upload vượt dung lượng cho phép.");
    }

    var normalizedContentType = (storedObjectResult.Value.ContentType ?? string.Empty).Trim().ToLowerInvariant();
    if (!MediaPolicy.TryGetExtension(MediaPolicy.PhotoKind, normalizedContentType, out _))
    {
      await mediaStorage.DeleteObjectAsync(mediaPath, cancellationToken);
      return Error.Validation("UNSUPPORTED_CONTENT_TYPE", "File đã upload không đúng loại ảnh cho phép.");
    }

    return Result.Success();
  }

  public GroupMessageDto MapToDto(GroupMessage groupMessage, Group group, GroupMessage? replyTarget = null)
  {
    var fallbackSender = group.MemberOf(groupMessage.SenderId)?.User;
    return groupMessage.ToChatDto(mediaStorage, fallbackSender, replyTarget, timeProvider.GetUtcNow());
  }

  public async Task BroadcastAndNotifyNewMessageAsync(
    Group group,
    GroupMessage groupMessage,
    GroupMessageDto messageDto,
    CancellationToken cancellationToken = default)
  {
    await groupChatBroadcaster.BroadcastMessageAsync(group.Id, messageDto, cancellationToken);

    var otherMemberUserIds = group.Members
      .Where(groupMember => groupMember.UserId != groupMessage.SenderId)
      .Select(groupMember => groupMember.UserId)
      .ToList();

    if (otherMemberUserIds.Count == 0) return;

    var isUrgent = groupMessage.Type == GroupMessageType.Quick && groupMessage.QuickType == QuickMessages.NeedHelp;
    var senderName = string.IsNullOrWhiteSpace(messageDto.SenderName) ? "Thành viên" : messageDto.SenderName;
    var pushContent = BuildPushContent(group, groupMessage, senderName, isUrgent);

    await pushNotifier.NotifyUsersAsync(otherMemberUserIds, pushContent, cancellationToken);
  }

  public Task BroadcastDeletedAsync(Guid groupId, Guid messageId, DateTimeOffset deletedAt, CancellationToken cancellationToken = default) =>
    groupChatBroadcaster.BroadcastMessageDeletedAsync(groupId, messageId, deletedAt, cancellationToken);

  private static PushContent BuildPushContent(Group group, GroupMessage groupMessage, string senderName, bool isUrgent)
  {
    var title = isUrgent
      ? $"RoadMate KHẨN CẤP: {QuickMessages.Label(QuickMessages.NeedHelp)}"
      : $"RoadMate nhóm: {group.Name}";

    var body = groupMessage.Type switch
    {
      GroupMessageType.Quick => $"{senderName}: {groupMessage.Text ?? QuickMessages.Label(groupMessage.QuickType ?? string.Empty)}",
      GroupMessageType.Text => $"{senderName}: {Truncate(groupMessage.Text)}",
      GroupMessageType.Image => string.IsNullOrWhiteSpace(groupMessage.Text)
        ? $"{senderName} đã gửi một hình ảnh"
        : $"{senderName}: {Truncate(groupMessage.Text)}",
      GroupMessageType.Location => string.IsNullOrWhiteSpace(groupMessage.PlaceName)
        ? $"{senderName} đã chia sẻ một vị trí"
        : $"{senderName} đã chia sẻ vị trí: {groupMessage.PlaceName}",
      _ => $"{senderName} đã gửi tin nhắn mới"
    };

    var payloadData = new Dictionary<string, string>
    {
      ["type"] = "group_message",
      ["groupId"] = group.Id.ToString(),
      ["messageId"] = groupMessage.Id.ToString(),
      ["messageType"] = EnumWire.ToWire(groupMessage.Type),
      ["senderName"] = senderName,
      ["priority"] = isUrgent ? "urgent" : "normal"
    };
    if (!string.IsNullOrWhiteSpace(groupMessage.QuickType))
    {
      payloadData["quickType"] = groupMessage.QuickType;
    }

    return new PushContent(title, body, payloadData);
  }

  private static string Truncate(string? value)
  {
    if (string.IsNullOrWhiteSpace(value)) return string.Empty;
    var trimmed = value.Trim();
    return trimmed.Length <= MaxPushPreviewLength
      ? trimmed
      : string.Concat(trimmed.AsSpan(0, MaxPushPreviewLength - 1), "…");
  }
}
