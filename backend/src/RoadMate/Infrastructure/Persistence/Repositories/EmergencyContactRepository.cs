using Microsoft.EntityFrameworkCore;
using RoadMate.Application.Abstractions.Identity;
using RoadMate.Application.Abstractions.Persistence;
using RoadMate.Domain.Users;

namespace RoadMate.Infrastructure.Persistence.Repositories;

public class EmergencyContactRepository(AppDbContext dbContext, ICurrentUser currentUser, TimeProvider timeProvider)
  : SoftDeleteRepositoryBase<EmergencyContact>(dbContext, currentUser, timeProvider), IEmergencyContactRepository
{
  public async Task<IReadOnlyList<EmergencyContact>> ListForUserAsync(Guid userId, CancellationToken cancellationToken = default) =>
    await Set.AsNoTracking().Where(emergencyContact => emergencyContact.UserId == userId).OrderBy(emergencyContact => emergencyContact.Priority).ThenBy(emergencyContact => emergencyContact.CreatedAt).ThenBy(emergencyContact => emergencyContact.Id).ToListAsync(cancellationToken);

  public Task<EmergencyContact?> GetOwnedAsync(Guid userId, Guid contactId, CancellationToken cancellationToken = default) =>
    Set.FirstOrDefaultAsync(emergencyContact => emergencyContact.Id == contactId && emergencyContact.UserId == userId, cancellationToken);

  public async Task<IReadOnlyList<Guid>> FilterOwnedIdsAsync(Guid userId, IReadOnlyCollection<Guid> contactIds, CancellationToken cancellationToken = default) =>
    await Set.AsNoTracking().Where(emergencyContact => emergencyContact.UserId == userId && contactIds.Contains(emergencyContact.Id)).Select(emergencyContact => emergencyContact.Id).ToListAsync(cancellationToken);

  /// <summary>The trip's chosen contacts; falls back to all of the owner's contacts when none were chosen (or all chosen ones were deleted).</summary>
  public async Task<IReadOnlyList<AlertRecipient>> GetAlertRecipientsAsync(Guid tripId, Guid ownerId, CancellationToken cancellationToken = default)
  {
    var chosenContactIds = await Db.TripAlertRecipients.AsNoTracking().Where(recipient => recipient.TripId == tripId).Select(recipient => recipient.ContactId).ToListAsync(cancellationToken);
    var ownerContactsQuery = Set.AsNoTracking().Where(emergencyContact => emergencyContact.UserId == ownerId);
    var chosenContactsQuery = chosenContactIds.Count == 0 ? null : ownerContactsQuery.Where(emergencyContact => chosenContactIds.Contains(emergencyContact.Id));
    var emergencyContacts = chosenContactsQuery is null ? [] : await chosenContactsQuery.OrderBy(emergencyContact => emergencyContact.Priority).ThenBy(emergencyContact => emergencyContact.Id).ToListAsync(cancellationToken);
    if (emergencyContacts.Count == 0) emergencyContacts = await ownerContactsQuery.OrderBy(emergencyContact => emergencyContact.Priority).ThenBy(emergencyContact => emergencyContact.Id).ToListAsync(cancellationToken);
    var linkedUserIds = emergencyContacts.Where(emergencyContact => emergencyContact.LinkedUserId != null).Select(emergencyContact => emergencyContact.LinkedUserId!.Value).ToList();
    var fcmTokensByUserId = linkedUserIds.Count == 0 ? [] : await Db.Users.AsNoTracking().Where(user => linkedUserIds.Contains(user.Id) && user.FcmToken != null && user.FcmToken != "").ToDictionaryAsync(user => user.Id, user => user.FcmToken!, cancellationToken);
    return emergencyContacts.Select(emergencyContact => new AlertRecipient(emergencyContact.Id, emergencyContact.Name, emergencyContact.Phone, emergencyContact.LinkedUserId, emergencyContact.LinkedUserId is { } linkedUserId && fcmTokensByUserId.TryGetValue(linkedUserId, out var fcmToken) ? fcmToken : null)).ToList();
  }

  public async Task<int> LinkByPhoneAsync(string phoneNumber, Guid userId, CancellationToken cancellationToken = default)
  {
    var matchingContacts = await Set.Where(emergencyContact => emergencyContact.Phone == phoneNumber && emergencyContact.LinkedUserId == null && emergencyContact.UserId != userId).ToListAsync(cancellationToken);
    foreach (var emergencyContact in matchingContacts) emergencyContact.LinkTo(userId);
    return matchingContacts.Count;
  }
}
