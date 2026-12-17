using RoadMate.Domain.Users;

namespace RoadMate.Application.Abstractions.Identity;

/// <summary>Synchronizes a user's RoadMate role to Firebase Custom Claims when Firebase Admin SDK is configured.</summary>
public interface IAdminClaimsSync
{
  Task SyncRoleAsync(string firebaseUid, UserRole role, CancellationToken cancellationToken = default);
}
