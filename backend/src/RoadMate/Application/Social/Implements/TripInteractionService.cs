using RoadMate.Application.Abstractions.Persistence;
using RoadMate.Application.Social.DTOs.Responses;
using RoadMate.Application.Social.Interfaces;
using RoadMate.Application.Trips.Interfaces;
using RoadMate.Domain.Common;
using RoadMate.Domain.Social;
using RoadMate.Domain.Trips;

namespace RoadMate.Application.Social.Implements;

public sealed class TripInteractionService(
  ITripRepository tripRepository,
  ITripLikeRepository tripLikeRepository,
  ITripBookmarkRepository tripBookmarkRepository,
  ITripAccessPolicy tripAccessPolicy,
  IUnitOfWork unitOfWork,
  TimeProvider timeProvider) : ITripInteractionService
{
  public async Task<Result<TripLikeToggleResponse>> LikeAsync(Guid userId, Guid tripId, CancellationToken cancellationToken)
  {
    var trip = await tripRepository.GetByIdAsync(tripId, cancellationToken: cancellationToken);
    if (trip is null || !IsPublished(trip) || !await tripAccessPolicy.CanViewAsync(userId, trip, cancellationToken))
      return TripSocialErrors.TripNotVisible;

    await unitOfWork.ExecuteInTransactionAsync(async transactionCancellationToken =>
    {
      var tripLike = TripLike.Create(tripId, userId, timeProvider.GetUtcNow());
      var wasInserted = await tripLikeRepository.InsertIgnoreDuplicateAsync(tripLike, transactionCancellationToken);
      if (wasInserted)
      {
        await tripRepository.AdjustLikeCountAsync(tripId, 1, transactionCancellationToken);
      }
    }, cancellationToken);

    var updatedTrip = await tripRepository.GetByIdAsync(tripId, cancellationToken: cancellationToken);
    return new TripLikeToggleResponse(true, updatedTrip?.LikeCount ?? trip.LikeCount);
  }

  public async Task<Result<TripLikeToggleResponse>> UnlikeAsync(Guid userId, Guid tripId, CancellationToken cancellationToken)
  {
    var trip = await tripRepository.GetByIdAsync(tripId, cancellationToken: cancellationToken);
    if (trip is null) return TripSocialErrors.TripNotVisible;
    var canView = await tripAccessPolicy.CanViewAsync(userId, trip, cancellationToken);

    var wasDeleted = false;
    await unitOfWork.ExecuteInTransactionAsync(async transactionCancellationToken =>
    {
      wasDeleted = await tripLikeRepository.DeleteIfExistsAsync(tripId, userId, transactionCancellationToken);
      if (wasDeleted)
      {
        await tripRepository.AdjustLikeCountAsync(tripId, -1, transactionCancellationToken);
      }
    }, cancellationToken);

    if (!canView && !wasDeleted) return TripSocialErrors.TripNotVisible;
    if (!canView) return new TripLikeToggleResponse(false, 0);

    var updatedTrip = await tripRepository.GetByIdAsync(tripId, cancellationToken: cancellationToken);
    return new TripLikeToggleResponse(false, updatedTrip?.LikeCount ?? trip.LikeCount);
  }

  public async Task<Result<TripBookmarkToggleResponse>> BookmarkAsync(Guid userId, Guid tripId, CancellationToken cancellationToken)
  {
    var trip = await tripRepository.GetByIdAsync(tripId, cancellationToken: cancellationToken);
    if (trip is null || !IsPublished(trip) || !await tripAccessPolicy.CanViewAsync(userId, trip, cancellationToken))
      return TripSocialErrors.TripNotVisible;

    await unitOfWork.ExecuteInTransactionAsync(async transactionCancellationToken =>
    {
      var tripBookmark = TripBookmark.Create(tripId, userId, timeProvider.GetUtcNow());
      var wasInserted = await tripBookmarkRepository.InsertIgnoreDuplicateAsync(tripBookmark, transactionCancellationToken);
      if (wasInserted)
      {
        await tripRepository.AdjustBookmarkCountAsync(tripId, 1, transactionCancellationToken);
      }
    }, cancellationToken);

    var updatedTrip = await tripRepository.GetByIdAsync(tripId, cancellationToken: cancellationToken);
    return new TripBookmarkToggleResponse(true, updatedTrip?.BookmarkCount ?? trip.BookmarkCount);
  }

  public async Task<Result<TripBookmarkToggleResponse>> UnbookmarkAsync(Guid userId, Guid tripId, CancellationToken cancellationToken)
  {
    var trip = await tripRepository.GetByIdAsync(tripId, cancellationToken: cancellationToken);
    if (trip is null) return TripSocialErrors.TripNotVisible;
    var canView = await tripAccessPolicy.CanViewAsync(userId, trip, cancellationToken);

    var wasDeleted = false;
    await unitOfWork.ExecuteInTransactionAsync(async transactionCancellationToken =>
    {
      wasDeleted = await tripBookmarkRepository.DeleteIfExistsAsync(tripId, userId, transactionCancellationToken);
      if (wasDeleted)
      {
        await tripRepository.AdjustBookmarkCountAsync(tripId, -1, transactionCancellationToken);
      }
    }, cancellationToken);

    if (!canView && !wasDeleted) return TripSocialErrors.TripNotVisible;
    if (!canView) return new TripBookmarkToggleResponse(false, 0);

    var updatedTrip = await tripRepository.GetByIdAsync(tripId, cancellationToken: cancellationToken);
    return new TripBookmarkToggleResponse(false, updatedTrip?.BookmarkCount ?? trip.BookmarkCount);
  }

  private static bool IsPublished(Trip trip) => trip.Status == TripStatus.Finished && trip.Visibility != TripVisibility.Private;
}
