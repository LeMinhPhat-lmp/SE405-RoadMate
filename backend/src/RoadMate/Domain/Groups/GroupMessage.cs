using RoadMate.Domain.Abstractions;
using RoadMate.Domain.Common;
using RoadMate.Domain.Users;
using RoadMate.Domain.ValueObjects;

namespace RoadMate.Domain.Groups;

public sealed class GroupMessage : AuditableEntity
{
  public const int MaxTextLength = 2000;
  public const int MaxImageCaptionLength = 500;
  public const int MaxMediaPathLength = 512;
  public const int MaxPlaceNameLength = 200;
  public const int MaxClientIdLength = 64;
  public const int MaxQuickTypeLength = 32;

  private GroupMessage() { }

  public Guid GroupId { get; private set; }
  public Guid SenderId { get; private set; }
  public GroupMessageType Type { get; private set; } = GroupMessageType.Quick;
  public string? Text { get; private set; }
  public string? QuickType { get; private set; }
  public string? MediaPath { get; private set; }
  public double? Lat { get; private set; }
  public double? Lng { get; private set; }
  public string? PlaceName { get; private set; }
  public Guid? ReplyToMessageId { get; private set; }
  public string? ClientId { get; private set; }
  public DateTimeOffset? DeletedAt { get; private set; }
  public User? Sender { get; private set; }
  public GroupMessage? ReplyToMessage { get; private set; }

  public bool IsDeleted => DeletedAt.HasValue;

  public static Result<GroupMessage> CreateQuick(
    Guid groupId,
    Guid senderId,
    string? quickType,
    Guid? replyToMessageId = null,
    string? clientId = null)
  {
    var normalizedQuickType = string.IsNullOrWhiteSpace(quickType) ? string.Empty : quickType.Trim();
    if (!QuickMessages.IsValid(normalizedQuickType))
      return GroupErrors.InvalidMessage("quickType phải là một trong: " + string.Join(", ", QuickMessages.All) + ".");

    var clientIdResult = NormalizeClientId(clientId);
    if (clientIdResult.IsFailure) return clientIdResult.Error;

    return new GroupMessage
    {
      Id = Guid.NewGuid(),
      GroupId = groupId,
      SenderId = senderId,
      Type = GroupMessageType.Quick,
      QuickType = normalizedQuickType,
      Text = QuickMessages.Label(normalizedQuickType),
      ReplyToMessageId = replyToMessageId,
      ClientId = clientIdResult.Value
    };
  }

  public static Result<GroupMessage> CreateText(
    Guid groupId,
    Guid senderId,
    string? text,
    Guid? replyToMessageId = null,
    string? clientId = null)
  {
    var trimmedText = string.IsNullOrWhiteSpace(text) ? null : text.Trim();
    if (trimmedText is null || trimmedText.Length > MaxTextLength)
      return GroupErrors.InvalidMessage($"Nội dung tin nhắn văn bản phải từ 1 đến {MaxTextLength} ký tự.");

    var clientIdResult = NormalizeClientId(clientId);
    if (clientIdResult.IsFailure) return clientIdResult.Error;

    return new GroupMessage
    {
      Id = Guid.NewGuid(),
      GroupId = groupId,
      SenderId = senderId,
      Type = GroupMessageType.Text,
      Text = trimmedText,
      ReplyToMessageId = replyToMessageId,
      ClientId = clientIdResult.Value
    };
  }

  public static Result<GroupMessage> CreateImage(
    Guid groupId,
    Guid senderId,
    string? mediaPath,
    string? caption = null,
    Guid? replyToMessageId = null,
    string? clientId = null,
    string? senderFirebaseUid = null)
  {
    var trimmedMediaPath = string.IsNullOrWhiteSpace(mediaPath) ? null : mediaPath.Trim();
    var requiredPrefix = string.IsNullOrWhiteSpace(senderFirebaseUid)
      ? $"groups/{groupId}/chat/"
      : $"groups/{groupId}/chat/{senderFirebaseUid}/";
    if (trimmedMediaPath is null ||
        trimmedMediaPath.Length > MaxMediaPathLength ||
        !trimmedMediaPath.StartsWith(requiredPrefix, StringComparison.Ordinal) ||
        trimmedMediaPath.Length == requiredPrefix.Length ||
        trimmedMediaPath.Contains("..", StringComparison.Ordinal) ||
        trimmedMediaPath.Contains('\\', StringComparison.Ordinal) ||
        trimmedMediaPath.Contains('\n', StringComparison.Ordinal) ||
        trimmedMediaPath.Contains('\r', StringComparison.Ordinal))
    {
      return GroupErrors.InvalidMessage("mediaPath của ảnh chat không hợp lệ hoặc không thuộc nhóm này.");
    }

    var normalizedCaption = string.IsNullOrWhiteSpace(caption) ? null : caption.Trim();
    if (normalizedCaption is { Length: > MaxImageCaptionLength })
      return GroupErrors.InvalidMessage($"Chú thích ảnh tối đa {MaxImageCaptionLength} ký tự.");

    var clientIdResult = NormalizeClientId(clientId);
    if (clientIdResult.IsFailure) return clientIdResult.Error;

    return new GroupMessage
    {
      Id = Guid.NewGuid(),
      GroupId = groupId,
      SenderId = senderId,
      Type = GroupMessageType.Image,
      MediaPath = trimmedMediaPath,
      Text = normalizedCaption,
      ReplyToMessageId = replyToMessageId,
      ClientId = clientIdResult.Value
    };
  }

  public static Result<GroupMessage> CreateLocation(
    Guid groupId,
    Guid senderId,
    double latitude,
    double longitude,
    string? placeName = null,
    Guid? replyToMessageId = null,
    string? clientId = null)
  {
    var locationResult = GeoPoint.Create(latitude, longitude);
    if (locationResult.IsFailure)
      return GroupErrors.InvalidMessage("Toạ độ vị trí không hợp lệ.");

    var normalizedPlaceName = string.IsNullOrWhiteSpace(placeName) ? null : placeName.Trim();
    if (normalizedPlaceName is { Length: > MaxPlaceNameLength })
      return GroupErrors.InvalidMessage($"Tên địa điểm tối đa {MaxPlaceNameLength} ký tự.");

    var clientIdResult = NormalizeClientId(clientId);
    if (clientIdResult.IsFailure) return clientIdResult.Error;

    return new GroupMessage
    {
      Id = Guid.NewGuid(),
      GroupId = groupId,
      SenderId = senderId,
      Type = GroupMessageType.Location,
      Lat = locationResult.Value.Lat,
      Lng = locationResult.Value.Lng,
      PlaceName = normalizedPlaceName,
      ReplyToMessageId = replyToMessageId,
      ClientId = clientIdResult.Value
    };
  }

  public Result MarkDeleted(Guid actorUserId, Guid groupLeaderId, DateTimeOffset deletedAt)
  {
    if (actorUserId != SenderId && actorUserId != groupLeaderId)
      return GroupErrors.ForbiddenMessageDelete;

    if (DeletedAt.HasValue)
      return Result.Success();

    DeletedAt = deletedAt;
    Touch(deletedAt);
    return Result.Success();
  }

  private static Result<string?> NormalizeClientId(string? clientId)
  {
    if (string.IsNullOrWhiteSpace(clientId)) return (string?)null;
    var trimmedClientId = clientId.Trim();
    if (trimmedClientId.Length > MaxClientIdLength)
      return GroupErrors.InvalidMessage($"clientId tối đa {MaxClientIdLength} ký tự.");
    return trimmedClientId;
  }
}
