using Microsoft.EntityFrameworkCore;
using RoadMate.Application.Abstractions.Persistence;
using RoadMate.Domain.Alerts;

namespace RoadMate.Infrastructure.Persistence.Repositories;

public class NotificationDeliveryRepository(AppDbContext dbContext) : RepositoryBase<NotificationDelivery>(dbContext), INotificationDeliveryRepository
{
  public Task<bool> IsAcknowledgedAsync(NotificationDelivery delivery, CancellationToken cancellationToken) =>
    Db.AlertAcks.AnyAsync(ack => ack.AlertId == delivery.AlertId && ack.ContactId == delivery.ContactId && ack.AckedAt != null, cancellationToken);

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
    var contactId = delivery.ContactId;
    var row = await Db.Alerts.AsNoTracking()
      .Where(existingAlert => existingAlert.Id == delivery.AlertId)
      .Select(existingAlert => new
      {
        Alert = existingAlert,
        Owner = existingAlert.User,
        Contact = contactId != null
          ? Db.EmergencyContacts.AsNoTracking()
              .Where(contact => contact.Id == contactId.Value)
              .Select(contact => new
              {
                contact.Phone,
                PushToken = contact.LinkedUser != null ? contact.LinkedUser.FcmToken : null
              })
              .FirstOrDefault()
          : null,
        AckToken = contactId != null
          ? Db.AlertAcks.AsNoTracking()
              .Where(alertAck => alertAck.AlertId == existingAlert.Id && alertAck.ContactId == contactId.Value)
              .Select(alertAck => alertAck.Token)
              .FirstOrDefault()
          : null
      })
      .FirstOrDefaultAsync(cancellationToken);

    if (row is null || row.Owner is null) return null;
    return new DeliveryContext(row.Alert, row.Owner, delivery.ContactId, row.Contact?.Phone, row.AckToken, row.Contact?.PushToken);
  }

  public async Task<IReadOnlyList<NotificationDelivery>> ListByAlertAsync(Guid alertId, CancellationToken cancellationToken = default) =>
    await Set.AsNoTracking().Where(delivery => delivery.AlertId == alertId).ToListAsync(cancellationToken);
}
