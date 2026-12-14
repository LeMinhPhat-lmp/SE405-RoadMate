using Microsoft.Extensions.Options;
using RoadMate.Application.Abstractions.Persistence;
using RoadMate.Application.Social.DTOs.Requests;
using RoadMate.Application.Social.Interfaces;
using RoadMate.Application.Tracking;
using RoadMate.Application.Trips.DTOs.Responses;
using RoadMate.Application.Trips.Interfaces;
using RoadMate.Application.Trips.Mappers;
using RoadMate.Domain.Common;
using RoadMate.Domain.Social;
using RoadMate.Domain.Trips;

namespace RoadMate.Application.Social.Implements;

public sealed class TripCloneService(
  ITripRepository tripRepository,
  ITripAccessPolicy tripAccessPolicy,
  IUnitOfWork unitOfWork,
  IOptions<TrackingOptions> trackingOptions,
  ILogger<TripCloneService> logger) : ITripCloneService
{
  public async Task<Result<TripResponse>> CloneAsync(
    Guid userId,
    Guid sourceTripId,
    CloneTripRequest? request,
    CancellationToken cancellationToken)
  {
    var sourceTrip = await tripRepository.GetByIdWithDetailsAsync(sourceTripId, cancellationToken);
    if (sourceTrip is null || sourceTrip.Status != TripStatus.Finished || sourceTrip.Visibility == TripVisibility.Private || !await tripAccessPolicy.CanViewAsync(userId, sourceTrip, cancellationToken))
      return TripSocialErrors.TripNotVisible;

    if (!string.IsNullOrWhiteSpace(request?.Title) && request.Title.Trim().Length > Trip.MaxTitleLength)
      return TripSocialErrors.InvalidTitle;

    var clonedTrip = sourceTrip.CloneFor(userId, request?.Title);

    await unitOfWork.ExecuteInTransactionAsync(async transactionCancellationToken =>
    {
      await tripRepository.AddAsync(clonedTrip, transactionCancellationToken);
      await unitOfWork.SaveChangesAsync(transactionCancellationToken);
      await tripRepository.IncrementCloneCountAsync(sourceTripId, transactionCancellationToken);
    }, cancellationToken);

    logger.LogInformation("Người dùng {UserId} sao chép cung đường từ chuyến {SourceTripId} thành {ClonedTripId}", userId, sourceTripId, clonedTrip.Id);
    return clonedTrip.ToDto(trackingOptions.Value.BaseUrl);
  }
}
