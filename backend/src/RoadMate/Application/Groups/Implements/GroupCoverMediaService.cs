using Microsoft.Extensions.Options;
using RoadMate.Application.Abstractions.Persistence;
using RoadMate.Application.Abstractions.Storage;
using RoadMate.Application.Groups.DTOs.Requests;
using RoadMate.Application.Groups.DTOs.Responses;
using RoadMate.Application.Groups.Interfaces;
using RoadMate.Application.Journal;
using RoadMate.Domain.Common;
using RoadMate.Domain.Groups;

namespace RoadMate.Application.Groups.Implements;

public sealed class GroupCoverMediaService(
  IGroupRepository groupRepository,
  IMediaStorage mediaStorage,
  IOptions<StorageOptions> storageOptions) : IGroupCoverMediaService
{
  public async Task<Result<GroupCoverUploadUrlResponse>> CreateUploadUrlAsync(
    Guid userId,
    Guid groupId,
    GroupCoverUploadUrlRequest request,
    CancellationToken cancellationToken = default)
  {
    var group = await groupRepository.GetWithMembersAsync(groupId, cancellationToken);
    if (group is null || !group.IsMember(userId)) return GroupErrors.NotFound;
    if (group.LeaderId != userId) return GroupErrors.NotLeader;
    if (group.Status == GroupStatus.Closed) return GroupErrors.Closed;

    var normalizedContentType = (request.ContentType ?? string.Empty).Trim().ToLowerInvariant();
    if (!MediaPolicy.TryGetExtension(MediaPolicy.PhotoKind, normalizedContentType, out var fileExtension))
    {
      return Error.Validation("UNSUPPORTED_CONTENT_TYPE", $"contentType '{normalizedContentType}' không được hỗ trợ cho ảnh bìa nhóm.");
    }

    var maxBytes = MediaPolicy.MaxBytes(MediaPolicy.PhotoKind, storageOptions.Value);
    if (request.SizeBytes <= 0 || request.SizeBytes > maxBytes)
    {
      return Error.Validation("FILE_TOO_LARGE", $"Dung lượng ảnh bìa phải từ 1 đến {maxBytes} byte.");
    }

    var objectPath = GroupMediaPaths.BuildCoverPath(groupId, fileExtension);
    var signedUploadResult = mediaStorage.CreateUploadUrl(objectPath, normalizedContentType, maxBytes);
    if (signedUploadResult.IsFailure) return signedUploadResult.Error;

    return new GroupCoverUploadUrlResponse(
      signedUploadResult.Value.Url,
      objectPath,
      "PUT",
      signedUploadResult.Value.Headers,
      signedUploadResult.Value.ExpiresAt,
      maxBytes);
  }
}
