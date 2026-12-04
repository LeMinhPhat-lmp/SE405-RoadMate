using Microsoft.Extensions.Options;
using RoadMate.Application.Abstractions.Persistence;
using RoadMate.Application.Abstractions.Storage;
using RoadMate.Application.Journal.DTOs.Requests;
using RoadMate.Application.Journal.DTOs.Responses;
using RoadMate.Application.Journal.Interfaces;
using RoadMate.Application.Trips.Interfaces;
using RoadMate.Domain.Common;

namespace RoadMate.Application.Journal.Implements;

public class MediaService(
  ITripRepository tripRepository,
  IUserRepository userRepository,
  IMemoryRepository memoryRepository,
  ITripAccessPolicy tripAccessPolicy,
  IMediaStorage mediaStorage,
  IOptions<StorageOptions> storageOptions) : IMediaService
{
  public async Task<Result<UploadUrlResponse>> CreateUploadUrlAsync(Guid userId, Guid tripId, UploadUrlRequest request, CancellationToken cancellationToken)
  {
    if (await tripRepository.GetOwnedAsync(tripId, userId, cancellationToken) is null) return Errors.TripNotFound;
    var user = await userRepository.GetByIdAsync(userId, cancellationToken: cancellationToken);
    if (user is null) return Errors.UserNotSynced;
    var mediaKind = (request.Kind ?? "").Trim().ToLowerInvariant();
    var contentType = (request.ContentType ?? "").Trim().ToLowerInvariant();
    if (!MediaPolicy.TryGetExtension(mediaKind, contentType, out var fileExtension))
      return Error.Validation("UNSUPPORTED_CONTENT_TYPE", $"contentType '{contentType}' không được hỗ trợ cho {mediaKind}.");
    var maximumBytes = MediaPolicy.MaxBytes(mediaKind, storageOptions.Value);
    var objectPath = MediaPaths.Build(user.FirebaseUid, tripId, fileExtension);
    var signedUploadResult = mediaStorage.CreateUploadUrl(objectPath, contentType, maximumBytes);
    if (signedUploadResult.IsFailure) return signedUploadResult.Error;
    return new UploadUrlResponse(objectPath, signedUploadResult.Value.Url, "PUT", signedUploadResult.Value.Headers, signedUploadResult.Value.ExpiresAt, maximumBytes);
  }

  public async Task<Result<MediaUrlResponse>> GetDownloadUrlAsync(Guid userId, Guid memoryId, CancellationToken cancellationToken)
  {
    var memory = await memoryRepository.GetByIdAsync(memoryId, cancellationToken: cancellationToken);
    if (memory is null) return Errors.MemoryNotFound;
    var trip = await tripRepository.GetByIdAsync(memory.TripId, cancellationToken: cancellationToken);
    if (trip is null || !await tripAccessPolicy.CanViewAsync(userId, trip, cancellationToken)) return Errors.MemoryNotFound;
    if (string.IsNullOrEmpty(memory.MediaPath)) return Error.NotFound("NO_MEDIA", "Kỷ niệm này không có ảnh/video.");
    var signedUrlResult = mediaStorage.CreateDownloadUrl(memory.MediaPath);
    return signedUrlResult.IsFailure ? signedUrlResult.Error : new MediaUrlResponse(signedUrlResult.Value.Url, signedUrlResult.Value.ExpiresAt);
  }
}
