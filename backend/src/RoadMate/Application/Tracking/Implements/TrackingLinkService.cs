using Microsoft.Extensions.Options;
using RoadMate.Application.Abstractions.Persistence;
using RoadMate.Application.Common;
using RoadMate.Application.Tracking.DTOs.Responses;
using RoadMate.Application.Tracking.Interfaces;
using RoadMate.Domain.Common;

namespace RoadMate.Application.Tracking.Implements;

public class TrackingLinkService(ITripRepository tripRepository, IUnitOfWork unitOfWork, IOptions<TrackingOptions> trackingOptions) : ITrackingLinkService
{
  public async Task<Result<TrackingLinkResponse>> CreateLinkAsync(Guid userId, Guid tripId, CancellationToken cancellationToken)
  {
    var trip = await tripRepository.GetOwnedAsync(tripId, userId, cancellationToken);
    if (trip is null) return Errors.TripNotFound;
    var rotateResult = trip.RotateTrackingToken();      // a new token replaces the old one: the old link dies
    if (rotateResult.IsFailure) return rotateResult.Error;
    await unitOfWork.SaveChangesAsync(cancellationToken);
    return new TrackingLinkResponse(TrackingUrl.Build(trackingOptions.Value.BaseUrl, trip.TrackingToken)!, trip.TrackingToken!);
  }

  public async Task<Result> DisableLinkAsync(Guid userId, Guid tripId, CancellationToken cancellationToken)
  {
    var trip = await tripRepository.GetOwnedAsync(tripId, userId, cancellationToken);
    if (trip is null) return Errors.TripNotFound;
    trip.DisableTracking();
    await unitOfWork.SaveChangesAsync(cancellationToken);
    return Result.Success();
  }
}
