using RoadMate.Application.Common;
using RoadMate.Application.Journal.DTOs.Responses;
using RoadMate.Application.Social.DTOs.Requests;
using RoadMate.Application.Social.DTOs.Responses;
using RoadMate.Domain.Common;

namespace RoadMate.Application.Social.Interfaces;

public interface ITripFeedService
{
  Task<Result<CursorPage<PublicTripCardDto>>> ExploreAsync(
    Guid viewerUserId,
    PublicTripFeedQueryRequest request,
    CancellationToken cancellationToken);

  Task<Result<PublicTripDetailDto>> GetPublicDetailAsync(
    Guid viewerUserId,
    Guid tripId,
    CancellationToken cancellationToken);

  Task<Result<CursorPage<MemoryResponse>>> ListMemoriesAsync(
    Guid viewerUserId,
    Guid tripId,
    string? cursor,
    int? limit,
    CancellationToken cancellationToken);

  Task<Result<CursorPage<PublicTripCardDto>>> ListBookmarksAsync(
    Guid userId,
    string? cursor,
    int? limit,
    CancellationToken cancellationToken);
}
