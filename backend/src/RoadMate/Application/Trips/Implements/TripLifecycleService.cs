using Microsoft.Extensions.Options;
using RoadMate.Application.Abstractions.Persistence;
using RoadMate.Application.Common;
using RoadMate.Application.Tracking;
using RoadMate.Application.Trips.DTOs.Requests;
using RoadMate.Application.Trips.DTOs.Responses;
using RoadMate.Application.Trips.Interfaces;
using RoadMate.Application.Trips.Mappers;
using RoadMate.Domain.Common;
using RoadMate.Domain.Trips;

namespace RoadMate.Application.Trips.Implements;

/// <summary>Orchestration only: state rules live in <c>Trip</c>; closing the trip's alerts happens in an event handler inside the same transaction.</summary>
public class TripLifecycleService(ITripRepository tripRepository, IEmergencyContactRepository emergencyContactRepository, IUnitOfWork unitOfWork, ITripPointReader tripPointReader, IAlertRepository alertRepository,
  IOptions<TrackingOptions> trackingOptions, TimeProvider timeProvider, ILogger<TripLifecycleService> logger) : ITripLifecycleService
{
  private string BaseUrl => trackingOptions.Value.BaseUrl;

  public async Task<Result<StartTripResponse>> StartAsync(Guid userId, Guid tripId, StartTripRequest request, CancellationToken cancellationToken)
  {
    var trip = await tripRepository.GetOwnedWithDetailsAsync(tripId, userId, cancellationToken);
    if (trip is null) return Errors.TripNotFound;
    if (trip.Status != TripStatus.Draft) return Errors.TripNotDraft;
    if (await tripRepository.HasActiveAsync(userId, cancellationToken)) return Error.Conflict("ANOTHER_TRIP_ACTIVE", "Bạn đang có một chuyến khác đang chạy.");

    if (request.AlertContactIds is not null)
    {
      var resolvedContactIdsResult = await emergencyContactRepository.ResolveOwnedContactIdsAsync(userId, request.AlertContactIds, cancellationToken);
      if (resolvedContactIdsResult.IsFailure) return resolvedContactIdsResult.Error;
      trip.SetRecipients(resolvedContactIdsResult.Value);
    }
    var startResult = trip.Start(timeProvider.GetUtcNow(), request.ExpectedReturnTime.ToUtcOffset(), request.LiveShare);
    if (startResult.IsFailure) return startResult.Error;

    var configurationWarnings = new List<string>();
    if ((await emergencyContactRepository.ListForUserAsync(userId, cancellationToken)).Count == 0) configurationWarnings.Add("Bạn chưa có liên hệ khẩn cấp nào, cảnh báo sẽ không gửi được cho ai.");
    if (trip.ExpectedReturnTime is null) configurationWarnings.Add("Chưa đặt giờ dự kiến về nên sẽ không có cảnh báo về trễ.");
    try
    {
      await unitOfWork.SaveChangesAsync(cancellationToken);
    }
    catch (UniqueViolationException)
    {
      unitOfWork.DiscardChanges();
      return Error.Conflict("ANOTHER_TRIP_ACTIVE", "Bạn đang có một chuyến khác đang chạy.");
    }
    logger.LogInformation("Chuyến {TripId} bắt đầu (user {UserId}, liveShare {LiveShare}, {Warnings} cảnh báo cấu hình)", tripId, userId, trip.LiveShare, configurationWarnings.Count);
    var tripResponse = trip.ToDto(BaseUrl);
    return new StartTripResponse(tripResponse, tripResponse.TrackingUrl, configurationWarnings);
  }

  public async Task<Result<TripSummaryResponse>> FinishAsync(Guid userId, Guid tripId, CancellationToken cancellationToken)
  {
    var activeTripResult = await tripRepository.GetOwnedActiveAsync(tripId, userId, true, cancellationToken);
    if (activeTripResult.IsFailure) return activeTripResult.Error;
    var trip = activeTripResult.Value;
    var statisticsAccumulator = new TripStatisticsAccumulator();
    await foreach (var pointSample in tripPointReader.StreamAsync(tripId, cancellationToken).WithCancellation(cancellationToken))
    {
      statisticsAccumulator.Add(pointSample);
    }
    var tripStatistics = statisticsAccumulator.Build(await alertRepository.CountForTripAsync(tripId, cancellationToken));
    var finishResult = trip.Finish(timeProvider.GetUtcNow(), TimeSpan.FromMinutes(trackingOptions.Value.ExpireAfterFinishMinutes), tripStatistics);
    if (finishResult.IsFailure) return finishResult.Error;
    await unitOfWork.SaveChangesAsync(cancellationToken);   // TripFinished handler closes open alerts in this same transaction
    logger.LogInformation("Chuyến {TripId} kết thúc: {Km} km, {Alerts} cảnh báo", tripId, tripStatistics.DistanceKm, tripStatistics.AlertCount);
    return new TripSummaryResponse(trip.ToDto(BaseUrl), trip.Stats!.ToDto());
  }

  public async Task<Result<TripSummaryResponse>> SummaryAsync(Guid userId, Guid tripId, CancellationToken cancellationToken)
  {
    var trip = await tripRepository.GetOwnedWithDetailsAsync(tripId, userId, cancellationToken);
    if (trip is null) return Errors.TripNotFound;
    if (trip.Status != TripStatus.Finished || trip.Stats is null) return Error.Conflict("TRIP_NOT_FINISHED", "Chuyến chưa kết thúc.");
    return new TripSummaryResponse(trip.ToDto(BaseUrl), trip.Stats.ToDto());
  }

  public Task<Result<TripResponse>> SetRestAsync(Guid userId, Guid tripId, int restDurationMinutes, CancellationToken cancellationToken) =>
    MutateActiveAsync(userId, tripId, trip => trip.SetRest(restDurationMinutes, timeProvider.GetUtcNow()), cancellationToken);

  public Task<Result<TripResponse>> ClearRestAsync(Guid userId, Guid tripId, CancellationToken cancellationToken) =>
    MutateActiveAsync(userId, tripId, trip => trip.ClearRest(), cancellationToken);

  /// <summary>Closing open <c>lateReturn</c> alerts is done by the ExpectedReturnExtended handler (same transaction).</summary>
  public Task<Result<TripResponse>> ExtendReturnAsync(Guid userId, Guid tripId, DateTime expectedReturnTime, CancellationToken cancellationToken) =>
    MutateActiveAsync(userId, tripId, trip => trip.ExtendExpectedReturn(expectedReturnTime.ToUtcOffset(), timeProvider.GetUtcNow()), cancellationToken);

  private async Task<Result<TripResponse>> MutateActiveAsync(Guid userId, Guid tripId, Func<Trip, Result> mutation, CancellationToken cancellationToken)
  {
    var activeTripResult = await tripRepository.GetOwnedActiveAsync(tripId, userId, true, cancellationToken);
    if (activeTripResult.IsFailure) return activeTripResult.Error;
    var mutationResult = mutation(activeTripResult.Value);
    if (mutationResult.IsFailure) return mutationResult.Error;
    await unitOfWork.SaveChangesAsync(cancellationToken);
    return activeTripResult.Value.ToDto(BaseUrl);
  }
}
