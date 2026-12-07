using RoadMate.Application.Abstractions.Persistence;
using RoadMate.Application.Accounts.DTOs.Responses;
using RoadMate.Application.Accounts.Interfaces;
using RoadMate.Application.Common;
using RoadMate.Application.Social.DTOs.Requests;
using RoadMate.Application.Social.DTOs.Responses;
using RoadMate.Application.Social.Interfaces;
using RoadMate.Domain.Common;

namespace RoadMate.Application.Accounts.Implements;

public sealed class UserProfileService(
  IUserProfileReadModel userProfileReadModel,
  ITripFeedService tripFeedService) : IUserProfileService
{
  public async Task<Result<UserProfileResponse>> GetProfileAsync(
    Guid viewerUserId,
    Guid targetUserId,
    CancellationToken cancellationToken = default)
  {
    var profile = await userProfileReadModel.GetPublicProfileAsync(viewerUserId, targetUserId, cancellationToken);
    return profile is null ? Errors.UserNotFound : profile;
  }

  public async Task<Result<CursorPage<PublicTripCardDto>>> ListPublicTripsAsync(
    Guid viewerUserId,
    Guid targetUserId,
    string? sort,
    string? cursor,
    int? limit,
    CancellationToken cancellationToken = default)
  {
    if (!await userProfileReadModel.ExistsAsync(targetUserId, cancellationToken))
      return Errors.UserNotFound;

    var feedQuery = new PublicTripFeedQueryRequest
    {
      Sort = sort,
      OwnerId = targetUserId,
      Cursor = cursor,
      Limit = limit
    };

    return await tripFeedService.ExploreAsync(viewerUserId, feedQuery, cancellationToken);
  }
}
