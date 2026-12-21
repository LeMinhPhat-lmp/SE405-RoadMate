using RoadMate.Domain.Users;

namespace RoadMate.Application.Abstractions.Persistence;

public interface IUserRepository : IGenericRepository<User>, ISoftDeleteRepository<User>
{
  /// <summary>Tracked, with non-deleted contacts loaded (needed for the 5-contact rule).</summary>
  Task<User?> GetWithContactsAsync(Guid userId, CancellationToken cancellationToken = default);
  Task<User?> GetByFirebaseUidAsync(string firebaseUid, CancellationToken cancellationToken = default);
  Task<Guid?> GetIdByFirebaseUidAsync(string firebaseUid, CancellationToken cancellationToken = default);
  Task<UserAuthContext?> GetAuthContextByFirebaseUidAsync(string firebaseUid, CancellationToken cancellationToken = default);
  Task<int> CountActiveAdminsAsync(CancellationToken cancellationToken = default);
  /// <summary>User whose VERIFIED phone equals <paramref name="normalizedPhoneNumber"/> (+84…).</summary>
  Task<Guid?> FindIdByVerifiedPhoneAsync(string normalizedPhoneNumber, CancellationToken cancellationToken = default);
  Task<IReadOnlyDictionary<Guid, string>> GetFcmTokensAsync(IReadOnlyCollection<Guid> userIds, CancellationToken cancellationToken = default);
  /// <summary>Clears an invalid/unregistered FCM token so dead devices are not retried forever.</summary>
  Task ClearFcmTokenAsync(string fcmToken, CancellationToken cancellationToken = default);
}
