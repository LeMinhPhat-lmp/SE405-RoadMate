using RoadMate.Application.Accounts.DTOs.Responses;
using RoadMate.Application.Common;
using RoadMate.Application.Social.DTOs.Responses;
using RoadMate.Domain.Common;

namespace RoadMate.Application.Accounts.Interfaces;

public interface IUserProfileService
{
  Task<Result<UserProfileResponse>> GetProfileAsync(Guid viewerUserId, Guid targetUserId, CancellationToken cancellationToken = default);
  Task<Result<CursorPage<PublicTripCardDto>>> ListPublicTripsAsync(
    Guid viewerUserId,
    Guid targetUserId,
    string? sort,
    string? cursor,
    int? limit,
    CancellationToken cancellationToken = default);
}
