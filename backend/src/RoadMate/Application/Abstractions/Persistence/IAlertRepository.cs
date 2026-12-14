using RoadMate.Domain.Alerts;

namespace RoadMate.Application.Abstractions.Persistence;

public interface IAlertRepository : IGenericRepository<Alert>
{
  /// <summary>Tracked alert of this user.</summary>
  Task<Alert?> GetOwnedAsync(Guid alertId, Guid userId, CancellationToken cancellationToken = default);
  Task<Alert?> GetByClientIdAsync(Guid userId, string clientId, CancellationToken cancellationToken = default);
  /// <summary>Tracked open (pending/sent) alerts of a trip, optionally of one type.</summary>
  Task<IReadOnlyList<Alert>> ListOpenByTripAsync(Guid tripId, AlertType? alertType, CancellationToken cancellationToken = default);
  Task<bool> HasOpenAsync(Guid tripId, AlertType alertType, CancellationToken cancellationToken = default);
  Task<bool> ExistsSinceAsync(Guid tripId, AlertType alertType, DateTimeOffset since, CancellationToken cancellationToken = default);
  /// <summary>Atomically leases open alerts whose NextRepeatAt is due (FOR UPDATE SKIP LOCKED); other workers cannot take them until the lease expires.</summary>
  Task<IReadOnlyList<Guid>> ClaimDueForRepeatAsync(string workerId, DateTimeOffset currentTime, TimeSpan leaseDuration, int batchSize, CancellationToken cancellationToken = default);
  Task<int> CountForTripAsync(Guid tripId, CancellationToken cancellationToken = default);
}
