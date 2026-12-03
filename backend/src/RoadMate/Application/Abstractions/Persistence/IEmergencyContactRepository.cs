using RoadMate.Domain.Users;

namespace RoadMate.Application.Abstractions.Persistence;

public interface IEmergencyContactRepository : IGenericRepository<EmergencyContact>, ISoftDeleteRepository<EmergencyContact>
{
  /// <summary>No tracking, ordered by priority (bounded to 5 per user).</summary>
  Task<IReadOnlyList<EmergencyContact>> ListForUserAsync(Guid userId, CancellationToken cancellationToken = default);
  Task<EmergencyContact?> GetOwnedAsync(Guid userId, Guid contactId, CancellationToken cancellationToken = default);
  /// <summary>Of <paramref name="contactIds"/>, those that belong to <paramref name="userId"/> (and are not deleted).</summary>
  Task<IReadOnlyList<Guid>> FilterOwnedIdsAsync(Guid userId, IReadOnlyCollection<Guid> contactIds, CancellationToken cancellationToken = default);
  Task<IReadOnlyList<AlertRecipient>> GetAlertRecipientsAsync(Guid tripId, Guid ownerId, CancellationToken cancellationToken = default);
  /// <summary>Links (LinkedUserId) every not-yet-linked contact whose phone matches; returns how many were linked.</summary>
  Task<int> LinkByPhoneAsync(string normalizedPhoneNumber, Guid userId, CancellationToken cancellationToken = default);
}
