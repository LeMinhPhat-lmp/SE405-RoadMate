using RoadMate.Application.Abstractions.Persistence;
using RoadMate.Application.Common;
using RoadMate.Application.Tracking.DTOs.Requests;
using RoadMate.Application.Tracking.DTOs.Responses;
using RoadMate.Application.Tracking.Interfaces;
using RoadMate.Application.Trips;
using RoadMate.Domain.Common;
using RoadMate.Domain.Trips;
using RoadMate.Domain.ValueObjects;

namespace RoadMate.Application.Tracking.Implements;

/// <summary>
/// Hot path (every few seconds per rider): set-based writes, no aggregate graph. "Latest position wins" is enforced atomically in SQL;
/// when the position advanced the trip raises <c>LocationReported</c> (handlers close lost-signal alerts and update the group member).
/// </summary>
public class TelemetryService(ITripRepository tripRepository, ITripTelemetryWriter tripTelemetryWriter, IUnitOfWork unitOfWork, IGroupReadModel groupReadModel, TimeProvider timeProvider) : ITelemetryService
{
  public async Task<Result> AddPointsAsync(Guid userId, Guid tripId, AddPointsRequest request, CancellationToken cancellationToken)
  {
    if (request.Points.Count == 0) return Result.Success();
    var activeTripResult = await tripRepository.GetOwnedActiveAsync(tripId, userId, false, cancellationToken);
    if (activeTripResult.IsFailure) return activeTripResult.Error;

    var orderedPointSamples = request.Points.Select(point => new TripPointSample(point.Lat, point.Lng, point.Speed, point.Altitude, point.Battery, point.RecordedAt.ToUtcOffset())).OrderBy(pointSample => pointSample.RecordedAt).ToList();
    await tripTelemetryWriter.AppendPointsAsync(tripId, orderedPointSamples, cancellationToken);
    var latestPointSample = orderedPointSamples[^1];
    return await ReportAsync(activeTripResult.Value, new TripLiveUpdate(tripId, GeoPoint.Create(latestPointSample.Lat, latestPointSample.Lng).Value, latestPointSample.Speed, latestPointSample.Battery, true, latestPointSample.RecordedAt, timeProvider.GetUtcNow()), cancellationToken);
  }

  public async Task<Result<HeartbeatResponse>> HeartbeatAsync(Guid userId, Guid tripId, HeartbeatRequest request, CancellationToken cancellationToken)
  {
    var activeTripResult = await tripRepository.GetOwnedActiveAsync(tripId, userId, false, cancellationToken);
    if (activeTripResult.IsFailure) return activeTripResult.Error;
    var currentTime = timeProvider.GetUtcNow();
    var reportResult = await ReportAsync(activeTripResult.Value, new TripLiveUpdate(tripId, GeoPoint.Create(request.Lat, request.Lng).Value, request.Speed, request.Battery, request.NetworkOk, currentTime, currentTime), cancellationToken);
    if (reportResult.IsFailure) return reportResult.Error;
    var groupSnapshot = activeTripResult.Value.GroupId is { } groupId ? await groupReadModel.GetSnapshotAsync(groupId, userId, request.MessagesSince.ToUtcOffset(), 50, cancellationToken) : null;
    return new HeartbeatResponse(groupSnapshot);
  }

  private async Task<Result> ReportAsync(Trip trip, TripLiveUpdate liveUpdate, CancellationToken cancellationToken)
  {
    var positionAdvanced = await tripTelemetryWriter.UpsertLiveIfNewerAsync(liveUpdate, cancellationToken);
    if (!positionAdvanced && !trip.LostSignalAlertOpen) return Result.Success();
    trip.ReportLocation(liveUpdate.Location, liveUpdate.Battery, liveUpdate.ReceivedAt, positionAdvanced);
    await unitOfWork.SaveChangesAsync(cancellationToken);                       // LocationReported → lost-signal closing + group position (same transaction)
    return Result.Success();
  }
}
