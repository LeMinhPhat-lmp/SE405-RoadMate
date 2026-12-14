using Microsoft.Extensions.Options;
using RoadMate.Application.Abstractions.Persistence;
using RoadMate.Application.Abstractions.Storage;
using RoadMate.Application.Journal.Interfaces;
using RoadMate.Domain.Common;
using RoadMate.Domain.Groups;
using RoadMate.Domain.Trips;

namespace RoadMate.Application.Journal.Implements;

public class MediaReferenceChecker(IUserRepository userRepository, IMediaStorage mediaStorage, IOptions<StorageOptions> storageOptions, ILogger<MediaReferenceChecker> logger) : IMediaReferenceChecker
{
  public async Task<Result> CheckAsync(Guid userId, Guid tripId, MemoryType memoryType, string? mediaPath, string? currentMediaPath, CancellationToken cancellationToken, MemoryType? currentMemoryType = null)
  {
    if (memoryType == MemoryType.Note || string.IsNullOrEmpty(mediaPath)) return Result.Success();
    if (mediaPath == currentMediaPath && currentMemoryType == memoryType) return Result.Success();
    var user = await userRepository.GetByIdAsync(userId, cancellationToken: cancellationToken);
    if (user is null) return Errors.UserNotSynced;
    if (!MediaPaths.IsOwnedBy(mediaPath, user.FirebaseUid, tripId))
    {
      logger.LogWarning("User {UserId} gửi mediaPath không thuộc chuyến {TripId}", userId, tripId);
      return Error.Validation("INVALID_MEDIA_PATH", "mediaPath không thuộc chuyến đi/tài khoản của bạn.");
    }
    var settings = storageOptions.Value;
    if (!settings.VerifyOnCreate) return Result.Success();
    var mediaKind = EnumWire.ToWire(memoryType);
    return await VerifyStoredObjectAsync(mediaPath, mediaKind, settings, cancellationToken);
  }

  public async Task<Result> CheckGroupCoverAsync(Guid groupId, string? mediaPath, string? currentMediaPath, CancellationToken cancellationToken)
  {
    if (string.IsNullOrWhiteSpace(mediaPath)) return Result.Success();
    var trimmedPath = mediaPath.Trim();
    if (!GroupMediaPaths.IsValidCoverPath(groupId, trimmedPath))
    {
      logger.LogWarning("Đường dẫn ảnh bìa nhóm {GroupId} không hợp lệ: {MediaPath}", groupId, trimmedPath);
      return GroupErrors.InvalidCoverMediaPath;
    }
    if (string.Equals(trimmedPath, currentMediaPath, StringComparison.Ordinal)) return Result.Success();

    var settings = storageOptions.Value;
    if (!settings.VerifyOnCreate) return Result.Success();
    return await VerifyStoredObjectAsync(trimmedPath, MediaPolicy.PhotoKind, settings, cancellationToken);
  }

  private async Task<Result> VerifyStoredObjectAsync(string mediaPath, string mediaKind, StorageOptions settings, CancellationToken cancellationToken)
  {
    var storedObjectResult = await mediaStorage.GetObjectAsync(mediaPath, cancellationToken);
    if (storedObjectResult.IsFailure) return storedObjectResult.Error;
    if (storedObjectResult.Value.SizeBytes > MediaPolicy.MaxBytes(mediaKind, settings))
    {
      await mediaStorage.DeleteObjectAsync(mediaPath, cancellationToken);
      return Error.Validation("FILE_TOO_LARGE", "File đã upload vượt dung lượng cho phép.");
    }
    if (!MediaPolicy.TryGetExtension(mediaKind, (storedObjectResult.Value.ContentType ?? "").ToLowerInvariant(), out _))
    {
      await mediaStorage.DeleteObjectAsync(mediaPath, cancellationToken);
      return Error.Validation("UNSUPPORTED_CONTENT_TYPE", "File đã upload không đúng loại ảnh/video cho phép.");
    }
    return Result.Success();
  }
}
