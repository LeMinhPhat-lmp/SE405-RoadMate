using Microsoft.EntityFrameworkCore;
using RoadMate.Application.Abstractions.Persistence;
using RoadMate.Domain.Alerts;

namespace RoadMate.Infrastructure.Persistence.Repositories;

public class NotificationDeliveryRepository(AppDbContext dbContext) : RepositoryBase<NotificationDelivery>(dbContext), INotificationDeliveryRepository
{
  public Task<bool> ExistsAsync(Guid alertId, NotificationKind notificationKind, int sequence, CancellationToken cancellationToken = default) =>
    Set.AnyAsync(delivery => delivery.AlertId == alertId && delivery.Kind == notificationKind && delivery.Sequence == sequence, cancellationToken);

  /// <summary>
  /// Sweeps expired Processing rows that already reached <paramref name="maxAttempts"/> to Failed, then atomically claims due rows
  /// with FOR UPDATE SKIP LOCKED so several workers never take the same row. Returns IDs only so each row runs in its own DI scope.
  /// </summary>
  public async Task<IReadOnlyList<Guid>> ClaimDueAsync(string workerId, DateTimeOffset currentTime, TimeSpan leaseDuration, int batchSize, int maxAttempts, CancellationToken cancellationToken = default)
  {
    var nowUtc = currentTime.UtcDateTime;
    var lockedUntilUtc = (currentTime + leaseDuration).UtcDateTime;
    const string exhaustedError = "Đã vượt quá số lần thử lại sau khi hết hạn khoá.";

    await Db.Database.ExecuteSqlInterpolatedAsync($"""
      UPDATE "NotificationDeliveries"
      SET "Status"='failed', "LockedBy"=NULL, "LockedUntil"=NULL, "Error"=COALESCE("Error", {exhaustedError})
      WHERE "Status"='processing' AND "LockedUntil" < {nowUtc} AND "Attempts" >= {maxAttempts}
      """, cancellationToken);

    return await Db.Database.SqlQuery<Guid>($"""
      UPDATE "NotificationDeliveries" SET "Status"='processing', "Attempts"="Attempts"+1, "LockedBy"={workerId}, "LockedUntil"={lockedUntilUtc}
      WHERE "Id" IN (
        SELECT "Id" FROM "NotificationDeliveries"
        WHERE (("Status"='queued' AND "NextAttemptAt" <= {nowUtc}) OR ("Status"='processing' AND "LockedUntil" < {nowUtc}))
          AND "Attempts" < {maxAttempts}
        ORDER BY "NextAttemptAt" LIMIT {batchSize} FOR UPDATE SKIP LOCKED)
      RETURNING "Id" AS "Value"
      """).ToListAsync(cancellationToken);
  }

  public async Task<DeliveryContext?> LoadContextAsync(NotificationDelivery delivery, CancellationToken cancellationToken = default)
  {
    var alert = await Db.Alerts.AsNoTracking().FirstOrDefaultAsync(existingAlert => existingAlert.Id == delivery.AlertId, cancellationToken);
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
