using Microsoft.EntityFrameworkCore;
using RoadMate.Application.Abstractions.Persistence;
using RoadMate.Domain.Alerts;

namespace RoadMate.Infrastructure.Persistence.Repositories;

public class NotificationDeliveryRepository(AppDbContext dbContext) : RepositoryBase<NotificationDelivery>(dbContext), INotificationDeliveryRepository
{
  public Task<bool> ExistsAsync(Guid alertId, NotificationKind notificationKind, int sequence, CancellationToken cancellationToken = default) =>
    Set.AnyAsync(delivery => delivery.AlertId == alertId && delivery.Kind == notificationKind && delivery.Sequence == sequence, cancellationToken);

  /// <summary>
  /// Same transition as <c>NotificationDelivery.Claim</c>, done atomically in SQL with FOR UPDATE SKIP LOCKED so several workers never take the same row.
  /// A row left in Processing by a crashed worker becomes claimable again once its lease expired.
  /// </summary>
  public async Task<IReadOnlyList<NotificationDelivery>> ClaimDueAsync(string workerId, DateTimeOffset currentTime, TimeSpan leaseDuration, int batchSize, CancellationToken cancellationToken = default)
  {
    var claimedDeliveryIds = await Db.Database.SqlQuery<Guid>($"""
      UPDATE "NotificationDeliveries" SET "Status"='processing', "Attempts"="Attempts"+1, "LockedBy"={workerId}, "LockedUntil"={(currentTime + leaseDuration).UtcDateTime}
      WHERE "Id" IN (
        SELECT "Id" FROM "NotificationDeliveries"
        WHERE ("Status"='queued' AND "NextAttemptAt" <= {currentTime.UtcDateTime}) OR ("Status"='processing' AND "LockedUntil" < {currentTime.UtcDateTime})
        ORDER BY "NextAttemptAt" LIMIT {batchSize} FOR UPDATE SKIP LOCKED)
      RETURNING "Id" AS "Value"
      """).ToListAsync(cancellationToken);
    return claimedDeliveryIds.Count == 0 ? [] : await Set.Where(delivery => claimedDeliveryIds.Contains(delivery.Id)).ToListAsync(cancellationToken);
  }

  public async Task<DeliveryContext?> LoadContextAsync(NotificationDelivery delivery, CancellationToken cancellationToken = default)
  {
    var alert = await Db.Alerts.FirstOrDefaultAsync(existingAlert => existingAlert.Id == delivery.AlertId, cancellationToken);
    if (alert is null) return null;
    var owner = await Db.Users.AsNoTracking().FirstOrDefaultAsync(user => user.Id == alert.UserId, cancellationToken);
    if (owner is null) return null;
    var emergencyContact = delivery.ContactId is { } contactId ? await Db.EmergencyContacts.AsNoTracking().FirstOrDefaultAsync(contact => contact.Id == contactId, cancellationToken) : null;
    var ackToken = delivery.ContactId is { } ackContactId ? await Db.AlertAcks.AsNoTracking().Where(alertAck => alertAck.AlertId == alert.Id && alertAck.ContactId == ackContactId).Select(alertAck => alertAck.Token).FirstOrDefaultAsync(cancellationToken) : null;
    var pushToken = emergencyContact?.LinkedUserId is { } linkedUserId ? await Db.Users.AsNoTracking().Where(user => user.Id == linkedUserId).Select(user => user.FcmToken).FirstOrDefaultAsync(cancellationToken) : null;
    return new DeliveryContext(alert, owner, delivery.ContactId, emergencyContact?.Phone, ackToken, pushToken);
  }

  public async Task<IReadOnlyList<NotificationDelivery>> ListByAlertAsync(Guid alertId, CancellationToken cancellationToken = default) =>
    await Set.AsNoTracking().Where(delivery => delivery.AlertId == alertId).ToListAsync(cancellationToken);
}
