using Microsoft.Extensions.Options;
using RoadMate.Application.Abstractions.Persistence;
using RoadMate.Application.Abstractions.Storage;
using RoadMate.Application.Journal.Interfaces;
using RoadMate.Domain.Common;
using RoadMate.Domain.Trips;

namespace RoadMate.Application.Journal.Implements;

public class MediaReferenceChecker(IUserRepository userRepository, IMediaStorage mediaStorage, IOptions<StorageOptions> storageOptions, ILogger<MediaReferenceChecker> logger) : IMediaReferenceChecker
{
  public async Task<Result> CheckAsync(Guid userId, Guid tripId, MemoryType memoryType, string? mediaPath, string? currentMediaPath, CancellationToken cancellationToken)
  {
    if (memoryType == MemoryType.Note || string.IsNullOrEmpty(mediaPath) || mediaPath == currentMediaPath) return Result.Success();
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
    var storedObjectResult = await mediaStorage.GetObjectAsync(mediaPath, cancellationToken);
    if (storedObjectResult.IsFailure) return storedObjectResult.Error;
    if (storedObjectResult.Value.SizeBytes > MediaPolicy.MaxBytes(mediaKind, settings)) return Error.Validation("FILE_TOO_LARGE", "File đã upload vượt dung lượng cho phép.");
    if (!MediaPolicy.TryGetExtension(mediaKind, (storedObjectResult.Value.ContentType ?? "").ToLowerInvariant(), out _))
      return Error.Validation("UNSUPPORTED_CONTENT_TYPE", "File đã upload không đúng loại ảnh/video cho phép.");
    return Result.Success();
  }
}
