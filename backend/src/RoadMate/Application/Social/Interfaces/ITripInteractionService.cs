using RoadMate.Application.Social.DTOs.Responses;
using RoadMate.Domain.Common;

namespace RoadMate.Application.Social.Interfaces;

public interface ITripInteractionService
{
  Task<Result<TripLikeToggleResponse>> LikeAsync(Guid userId, Guid tripId, CancellationToken cancellationToken);
  Task<Result<TripLikeToggleResponse>> UnlikeAsync(Guid userId, Guid tripId, CancellationToken cancellationToken);
  Task<Result<TripBookmarkToggleResponse>> BookmarkAsync(Guid userId, Guid tripId, CancellationToken cancellationToken);
  Task<Result<TripBookmarkToggleResponse>> UnbookmarkAsync(Guid userId, Guid tripId, CancellationToken cancellationToken);
}
