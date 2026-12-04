using RoadMate.Application.Abstractions.Persistence;
using RoadMate.Application.Abstractions.Storage;
using RoadMate.Application.Groups.DTOs.Requests;
using RoadMate.Application.Groups.DTOs.Responses;
using RoadMate.Application.Groups.Interfaces;
using RoadMate.Application.Journal;
using RoadMate.Domain.Common;
using RoadMate.Domain.Groups;

namespace RoadMate.Application.Groups.Implements;

public sealed class GroupChatMediaService(
  IGroupRepository groupRepository,
  IUserRepository userRepository,
  IMediaStorage mediaStorage) : IGroupChatMediaService
{
  public const long MaxChatImageBytes = 10 * 1024 * 1024;

  public async Task<Result<ChatMediaUploadUrlResponse>> CreateUploadUrlAsync(
    Guid userId,
    Guid groupId,
    ChatMediaUploadUrlRequest request,
    CancellationToken cancellationToken = default)
  {
    var group = await groupRepository.GetWithMembersAsync(groupId, cancellationToken);
    if (group is null) return GroupErrors.NotFound;

    var canPostResult = group.EnsureCanPostMessage(userId);
    if (canPostResult.IsFailure) return canPostResult.Error;

    var user = await userRepository.GetByIdAsync(userId, cancellationToken: cancellationToken);
    if (user is null) return Errors.UserNotSynced;

    var normalizedContentType = (request.ContentType ?? string.Empty).Trim().ToLowerInvariant();
    if (!MediaPolicy.TryGetExtension(MediaPolicy.PhotoKind, normalizedContentType, out var fileExtension))
    {
      return Error.Validation("UNSUPPORTED_CONTENT_TYPE", $"contentType '{normalizedContentType}' không được hỗ trợ cho ảnh chat.");
    }

    if (request.SizeBytes <= 0 || request.SizeBytes > MaxChatImageBytes)
    {
      return Error.Validation("FILE_TOO_LARGE", $"Dung lượng ảnh chat phải từ 1 đến {MaxChatImageBytes} byte.");
    }

    var objectPath = $"groups/{groupId}/chat/{user.FirebaseUid}/{Guid.NewGuid():N}{fileExtension}";
    var signedUploadResult = mediaStorage.CreateUploadUrl(objectPath, normalizedContentType, MaxChatImageBytes);
    if (signedUploadResult.IsFailure) return signedUploadResult.Error;

    return new ChatMediaUploadUrlResponse(
      signedUploadResult.Value.Url,
      objectPath,
      "PUT",
      signedUploadResult.Value.Headers,
      signedUploadResult.Value.ExpiresAt,
      MaxChatImageBytes);
  }
}
