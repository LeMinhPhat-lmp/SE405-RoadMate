using RoadMate.Application.Abstractions.Persistence;
using RoadMate.Application.Abstractions.Storage;
using RoadMate.Application.Journal;
using RoadMate.Application.Social.DTOs.Requests;
using RoadMate.Application.Social.DTOs.Responses;
using RoadMate.Application.Social.Interfaces;
using RoadMate.Application.Social.Mappers;
using RoadMate.Domain.Common;
using RoadMate.Domain.Social;
using RoadMate.Domain.Trips;

namespace RoadMate.Application.Social.Implements;

public sealed class TripVisibilityService(
  ITripRepository tripRepository,
  IMemoryRepository memoryRepository,
  IUserRepository userRepository,
  IUnitOfWork unitOfWork,
  IMediaStorage mediaStorage,
  TimeProvider timeProvider,
  ILogger<TripVisibilityService> logger) : ITripVisibilityService
{
  public async Task<Result<TripVisibilityResponse>> UpdateVisibilityAsync(
    Guid userId,
    Guid tripId,
    UpdateTripVisibilityRequest request,
    CancellationToken cancellationToken)
  {
    var trip = await tripRepository.GetOwnedAsync(tripId, userId, cancellationToken);
    if (trip is null) return Errors.TripNotFound;

    if (!EnumWire.TryParse<TripVisibility>(request.Visibility?.Trim(), out var parsedVisibility))
      return TripSocialErrors.InvalidVisibility;

    var normalizeTagsResult = TripTags.Normalize(request.Tags);
    if (normalizeTagsResult.IsFailure) return normalizeTagsResult.Error;

    string? validatedCoverMediaPath = null;
    if (!string.IsNullOrWhiteSpace(request.CoverMediaPath))
    {
      var trimmedCoverPath = request.CoverMediaPath.Trim();
      if (trimmedCoverPath.Length > Trip.MaxCoverMediaPathLength) return TripSocialErrors.CoverMediaPathTooLong;

      var user = await userRepository.GetByIdAsync(userId, cancellationToken: cancellationToken);
      if (user is null) return Errors.UserNotSynced;

      var isOwnedMediaPath = MediaPaths.IsOwnedBy(trimmedCoverPath, user.FirebaseUid, tripId);
      if (!isOwnedMediaPath)
      {
        var tripMemories = await memoryRepository.ListByTripAsync(tripId, cancellationToken);
        isOwnedMediaPath = tripMemories.Any(memory => string.Equals(memory.MediaPath, trimmedCoverPath, StringComparison.Ordinal));
      }

      if (!isOwnedMediaPath) return TripSocialErrors.InvalidCoverMediaPath;
      validatedCoverMediaPath = trimmedCoverPath;
    }

    var updateResult = trip.UpdateVisibility(
      parsedVisibility,
      request.ShareCaption,
      validatedCoverMediaPath,
      normalizeTagsResult.Value,
      timeProvider.GetUtcNow());

    if (updateResult.IsFailure) return updateResult.Error;

    await unitOfWork.SaveChangesAsync(cancellationToken);
    logger.LogInformation("Cập nhật chế độ chia sẻ chuyến {TripId} thành {Visibility} bởi {UserId}", tripId, parsedVisibility, userId);

    return trip.ToVisibilityResponse(ResolveSignedUrl(trip.CoverMediaPath));
  }

  private string? ResolveSignedUrl(string? mediaPath)
  {
    if (string.IsNullOrWhiteSpace(mediaPath)) return null;
    var signedUrlResult = mediaStorage.CreateDownloadUrl(mediaPath);
    return signedUrlResult.IsSuccess ? signedUrlResult.Value.Url : null;
  }
}
