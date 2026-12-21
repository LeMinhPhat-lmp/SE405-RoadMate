using Microsoft.EntityFrameworkCore;
using RoadMate.Application.Abstractions.Identity;
using RoadMate.Application.Abstractions.Persistence;
using RoadMate.Domain.Users;

namespace RoadMate.Infrastructure.Persistence.Repositories;

public class UserRepository(AppDbContext dbContext, ICurrentUser currentUser, TimeProvider timeProvider) : SoftDeleteRepositoryBase<User>(dbContext, currentUser, timeProvider), IUserRepository
{
  public Task<User?> GetWithContactsAsync(Guid userId, CancellationToken cancellationToken = default) => Set.Include(user => user.Contacts).FirstOrDefaultAsync(user => user.Id == userId, cancellationToken);
  public Task<User?> GetByFirebaseUidAsync(string firebaseUid, CancellationToken cancellationToken = default) => Set.FirstOrDefaultAsync(user => user.FirebaseUid == firebaseUid, cancellationToken);

  public async Task<Guid?> GetIdByFirebaseUidAsync(string firebaseUid, CancellationToken cancellationToken = default) =>
    await Set.AsNoTracking().Where(user => user.FirebaseUid == firebaseUid).Select(user => (Guid?)user.Id).FirstOrDefaultAsync(cancellationToken);

  public Task<UserAuthContext?> GetAuthContextByFirebaseUidAsync(string firebaseUid, CancellationToken cancellationToken = default) =>
    Set.AsNoTracking()
      .Where(user => user.FirebaseUid == firebaseUid)
      .Select(user => new UserAuthContext(user.Id, user.Role, user.IsBanned, user.BanReason))
      .FirstOrDefaultAsync(cancellationToken);

  public Task<int> CountActiveAdminsAsync(CancellationToken cancellationToken = default) =>
    Set.AsNoTracking().CountAsync(user => user.Role == UserRole.Admin && !user.IsBanned, cancellationToken);

  public async Task<Guid?> FindIdByVerifiedPhoneAsync(string phoneNumber, CancellationToken cancellationToken = default) =>
    await Set.AsNoTracking().Where(user => user.Phone == phoneNumber).OrderBy(user => user.CreatedAt).ThenBy(user => user.Id).Select(user => (Guid?)user.Id).FirstOrDefaultAsync(cancellationToken);

  public async Task<IReadOnlyDictionary<Guid, string>> GetFcmTokensAsync(IReadOnlyCollection<Guid> userIds, CancellationToken cancellationToken = default) =>
    await Set.AsNoTracking().Where(user => userIds.Contains(user.Id) && user.FcmToken != null && user.FcmToken != "").ToDictionaryAsync(user => user.Id, user => user.FcmToken!, cancellationToken);

  public Task ClearFcmTokenAsync(string fcmToken, CancellationToken cancellationToken = default) =>
    string.IsNullOrWhiteSpace(fcmToken)
      ? Task.CompletedTask
      : Set.Where(user => user.FcmToken == fcmToken).ExecuteUpdateAsync(setters => setters.SetProperty(user => user.FcmToken, (string?)null), cancellationToken);
}
