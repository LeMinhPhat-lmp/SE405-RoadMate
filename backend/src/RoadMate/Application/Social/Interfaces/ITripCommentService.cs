using RoadMate.Application.Common;
using RoadMate.Application.Social.DTOs.Requests;
using RoadMate.Application.Social.DTOs.Responses;
using RoadMate.Domain.Common;

namespace RoadMate.Application.Social.Interfaces;

public interface ITripCommentService
{
  Task<Result<CursorPage<TripCommentDto>>> ListCommentsAsync(
    Guid viewerUserId,
    Guid tripId,
    Guid? parentCommentId,
    string? cursor,
    int? limit,
    CancellationToken cancellationToken);

  Task<Result<TripCommentDto>> AddCommentAsync(
    Guid userId,
    Guid tripId,
    CreateTripCommentRequest request,
    CancellationToken cancellationToken);

  Task<Result> DeleteCommentAsync(
    Guid userId,
    Guid tripId,
    Guid commentId,
    CancellationToken cancellationToken);
}
