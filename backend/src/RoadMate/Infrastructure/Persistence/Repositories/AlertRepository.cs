using Microsoft.EntityFrameworkCore;
using RoadMate.Application.Abstractions.Persistence;
using RoadMate.Domain.Alerts;

namespace RoadMate.Infrastructure.Persistence.Repositories;

public class AlertRepository(AppDbContext dbContext) : RepositoryBase<Alert>(dbContext), IAlertRepository
{
  public Task<Alert?> GetOwnedAsync(Guid alertId, Guid userId, CancellationToken cancellationToken = default) => Set.FirstOrDefaultAsync(alert => alert.Id == alertId && alert.UserId == userId, cancellationToken);
  public Task<Alert?> GetByClientIdAsync(Guid userId, string clientId, CancellationToken cancellationToken = default) => Set.FirstOrDefaultAsync(alert => alert.UserId == userId && alert.ClientId == clientId, cancellationToken);

  public async Task<IReadOnlyList<Alert>> ListOpenByTripAsync(Guid tripId, AlertType? alertType, CancellationToken cancellationToken = default) =>
    await Set.Where(alert => alert.TripId == tripId && (alert.Status == AlertStatus.Pending || alert.Status == AlertStatus.Sent) && (alertType == null || alert.Type == alertType)).ToListAsync(cancellationToken);

  public Task<bool> HasOpenAsync(Guid tripId, AlertType alertType, CancellationToken cancellationToken = default) =>
    Set.AnyAsync(alert => alert.TripId == tripId && alert.Type == alertType && (alert.Status == AlertStatus.Pending || alert.Status == AlertStatus.Sent), cancellationToken);

  public Task<bool> ExistsSinceAsync(Guid tripId, AlertType alertType, DateTimeOffset since, CancellationToken cancellationToken = default) =>
    Set.AnyAsync(alert => alert.TripId == tripId && alert.Type == alertType && alert.CreatedAt >= since, cancellationToken);

  public Task<int> CountForTripAsync(Guid tripId, CancellationToken cancellationToken = default) => Set.CountAsync(alert => alert.TripId == tripId, cancellationToken);

  /// <summary>Lease due alerts so concurrent workers (several instances) never repeat the same alert; the lease expires if a worker dies.</summary>
  public async Task<IReadOnlyList<Guid>> ClaimDueForRepeatAsync(string workerId, DateTimeOffset currentTime, TimeSpan leaseDuration, int batchSize, CancellationToken cancellationToken = default) =>
    await Db.Database.SqlQuery<Guid>($"""
      UPDATE "Alerts" SET "LockedBy" = {workerId}, "LockedUntil" = {(currentTime + leaseDuration).UtcDateTime}
      WHERE "Id" IN (
        SELECT "Id" FROM "Alerts"
        WHERE "Status" IN ('pending','sent') AND "NextRepeatAt" IS NOT NULL AND "NextRepeatAt" <= {currentTime.UtcDateTime}
          AND ("LockedUntil" IS NULL OR "LockedUntil" < {currentTime.UtcDateTime})
        ORDER BY "NextRepeatAt" LIMIT {batchSize} FOR UPDATE SKIP LOCKED)
      RETURNING "Id" AS "Value"
      """).ToListAsync(cancellationToken);
}
