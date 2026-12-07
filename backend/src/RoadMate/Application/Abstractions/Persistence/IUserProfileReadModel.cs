using RoadMate.Application.Accounts.DTOs.Responses;

namespace RoadMate.Application.Abstractions.Persistence;

public interface IUserProfileReadModel
{
  Task<bool> ExistsAsync(Guid userId, CancellationToken cancellationToken = default);
  Task<UserProfileResponse?> GetPublicProfileAsync(Guid viewerUserId, Guid targetUserId, CancellationToken cancellationToken = default);
}
