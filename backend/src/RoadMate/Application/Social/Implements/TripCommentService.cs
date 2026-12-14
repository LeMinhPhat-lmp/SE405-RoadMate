using RoadMate.Application.Abstractions.Messaging;
using RoadMate.Application.Abstractions.Persistence;
using RoadMate.Application.Common;
using RoadMate.Application.Social.DTOs.Requests;
using RoadMate.Application.Social.DTOs.Responses;
using RoadMate.Application.Social.Interfaces;
using RoadMate.Application.Social.Mappers;
using RoadMate.Application.Trips.Interfaces;
using RoadMate.Domain.Common;
using RoadMate.Domain.Social;
using RoadMate.Domain.Trips;

namespace RoadMate.Application.Social.Implements;

public sealed class TripCommentService(
  ITripRepository tripRepository,
  ITripCommentRepository tripCommentRepository,
  ITripAccessPolicy tripAccessPolicy,
  IUnitOfWork unitOfWork,
  IPushNotifier pushNotifier,
  TimeProvider timeProvider,
  ILogger<TripCommentService> logger) : ITripCommentService
{
  public const int MaxCommentLimit = 50;

  public async Task<Result<CursorPage<TripCommentDto>>> ListCommentsAsync(
    Guid viewerUserId,
    Guid tripId,
    Guid? parentCommentId,
    string? cursor,
    int? limit,
    CancellationToken cancellationToken)
  {
    if (!CursorPosition.TryDecode(cursor, out var cursorPosition)) return CursorPagination.InvalidCursor;

    var trip = await tripRepository.GetByIdAsync(tripId, cancellationToken: cancellationToken);
    if (trip is null || !await tripAccessPolicy.CanViewAsync(viewerUserId, trip, cancellationToken))
      return TripSocialErrors.TripNotVisible;

    var normalizedLimit = Math.Min(CursorPagination.NormalizeLimit(limit), MaxCommentLimit);
    var commentPage = await tripCommentRepository.ListPageByTripAsync(tripId, parentCommentId, cursorPosition, normalizedLimit, cancellationToken);
    return new CursorPage<TripCommentDto>(
      commentPage.Items.Select(comment => comment.ToDto()).ToList(),
      commentPage.NextCursor,
      commentPage.HasMore);
  }

  public async Task<Result<TripCommentDto>> AddCommentAsync(
    Guid userId,
    Guid tripId,
    CreateTripCommentRequest request,
    CancellationToken cancellationToken)
  {
    var trip = await tripRepository.GetByIdAsync(tripId, cancellationToken: cancellationToken);
    if (trip is null || trip.Status != TripStatus.Finished || trip.Visibility == TripVisibility.Private || !await tripAccessPolicy.CanViewAsync(userId, trip, cancellationToken))
      return TripSocialErrors.TripNotVisible;

    TripComment? parentComment = null;
    if (request.ParentCommentId is { } parentCommentId)
    {
      parentComment = await tripCommentRepository.GetByIdAndTripAsync(parentCommentId, tripId, cancellationToken: cancellationToken);
      if (parentComment is null) return TripSocialErrors.CommentNotFound;
      if (parentComment.ParentCommentId is not null) return TripSocialErrors.CommentNestingTooDeep;
    }

    var createCommentResult = TripComment.Create(tripId, userId, request.ParentCommentId, request.Content);
    if (createCommentResult.IsFailure) return createCommentResult.Error;

    var comment = createCommentResult.Value;
    await unitOfWork.ExecuteInTransactionAsync(async transactionCancellationToken =>
    {
      await tripCommentRepository.AddAsync(comment, transactionCancellationToken);
      await unitOfWork.SaveChangesAsync(transactionCancellationToken);
      await tripRepository.AdjustCommentCountAsync(tripId, 1, transactionCancellationToken);
    }, cancellationToken);

    var hydratedComment = await tripCommentRepository.GetByIdAndTripAsync(comment.Id, tripId, cancellationToken: cancellationToken) ?? comment;
    var authorDisplayName = string.IsNullOrWhiteSpace(hydratedComment.Author?.Name) ? "Một phượt thủ" : hydratedComment.Author.Name;

    await NotifyCommentParticipantsAsync(userId, trip.OwnerId, trip.Id, trip.Title, parentComment, hydratedComment.Id, authorDisplayName, cancellationToken);
    logger.LogInformation("Người dùng {UserId} thêm bình luận {CommentId} vào chuyến {TripId}", userId, hydratedComment.Id, tripId);
    return hydratedComment.ToDto();
  }

  public async Task<Result> DeleteCommentAsync(
    Guid userId,
    Guid tripId,
    Guid commentId,
    CancellationToken cancellationToken)
  {
    var trip = await tripRepository.GetByIdAsync(tripId, cancellationToken: cancellationToken);
    var comment = await tripCommentRepository.GetByIdAndTripAsync(commentId, tripId, cancellationToken: cancellationToken);
    if (trip is null || comment is null) return TripSocialErrors.CommentNotFound;

    if (comment.AuthorId != userId && trip.OwnerId != userId)
      return TripSocialErrors.ForbiddenCommentDelete;

    await unitOfWork.ExecuteInTransactionAsync(async transactionCancellationToken =>
    {
      var deletedCount = await tripCommentRepository.SoftDeleteIfActiveAsync(
        commentId,
        tripId,
        userId,
        timeProvider.GetUtcNow(),
        transactionCancellationToken);
      if (deletedCount > 0)
      {
        await tripRepository.AdjustCommentCountAsync(tripId, -deletedCount, transactionCancellationToken);
      }
    }, cancellationToken);

    logger.LogInformation("Người dùng {UserId} xoá bình luận {CommentId} ở chuyến {TripId}", userId, commentId, tripId);
    return Result.Success();
  }

  private async Task NotifyCommentParticipantsAsync(
    Guid commenterId,
    Guid tripOwnerId,
    Guid tripId,
    string tripTitle,
    TripComment? parentComment,
    Guid commentId,
    string authorDisplayName,
    CancellationToken cancellationToken)
  {
    if (tripOwnerId != commenterId)
    {
      await pushNotifier.NotifyUsersAsync([tripOwnerId], new PushContent(
        "Bình luận mới trên chuyến đi",
        $"{authorDisplayName} đã bình luận về \"{tripTitle}\".",
        new Dictionary<string, string>
        {
          ["type"] = "trip_comment",
          ["tripId"] = tripId.ToString(),
          ["commentId"] = commentId.ToString()
        }), cancellationToken);
    }

    if (parentComment is not null && parentComment.AuthorId != commenterId && parentComment.AuthorId != tripOwnerId)
    {
      await pushNotifier.NotifyUsersAsync([parentComment.AuthorId], new PushContent(
        "Phản hồi bình luận mới",
        $"{authorDisplayName} đã trả lời bình luận của bạn.",
        new Dictionary<string, string>
        {
          ["type"] = "trip_comment_reply",
          ["tripId"] = tripId.ToString(),
          ["commentId"] = commentId.ToString(),
          ["parentCommentId"] = parentComment.Id.ToString()
        }), cancellationToken);
    }
  }
}
