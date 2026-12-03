using RoadMate.Application.Alerts.DTOs.Requests;
using RoadMate.Domain.Common;

namespace RoadMate.Application.Alerts.Interfaces;

public interface IAlertLifecycleService
{
  Task<Result> UpdateLocationAsync(Guid userId, Guid alertId, AlertLocationRequest request, CancellationToken cancellationToken);
  /// <summary>"Tôi ổn" (false alarm).</summary>
  Task<Result> CancelAsync(Guid userId, Guid alertId, CancellationToken cancellationToken);
  /// <summary>Confirmed safe.</summary>
  Task<Result> ResolveAsync(Guid userId, Guid alertId, CancellationToken cancellationToken);
}
