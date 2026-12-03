using RoadMate.Application.Abstractions.Persistence;
using RoadMate.Application.Alerts.DTOs.Requests;
using RoadMate.Domain.Alerts;
using RoadMate.Domain.Common;
using RoadMate.Domain.ValueObjects;
using RoadMate.Application.Alerts.Interfaces;

namespace RoadMate.Application.Alerts.Implements;

public class AlertLifecycleService(IAlertRepository alertRepository, IUnitOfWork unitOfWork, TimeProvider timeProvider) : IAlertLifecycleService
{
  public async Task<Result> UpdateLocationAsync(Guid userId, Guid alertId, AlertLocationRequest request, CancellationToken cancellationToken)
  {
    var alert = await alertRepository.GetOwnedAsync(alertId, userId, cancellationToken);
    if (alert is null) return Errors.AlertNotFound;
    var locationResult = GeoPoint.Create(request.Lat, request.Lng);
    if (locationResult.IsFailure) return locationResult.Error;
    var updateResult = alert.UpdateLocation(locationResult.Value, request.Battery);
    if (updateResult.IsFailure) return updateResult.Error;
    await unitOfWork.SaveChangesAsync(cancellationToken);
    return Result.Success();
  }

  public Task<Result> CancelAsync(Guid userId, Guid alertId, CancellationToken cancellationToken) => CloseAsync(userId, alertId, AlertStatus.Cancelled, cancellationToken);
  public Task<Result> ResolveAsync(Guid userId, Guid alertId, CancellationToken cancellationToken) => CloseAsync(userId, alertId, AlertStatus.Resolved, cancellationToken);

  /// <summary>The AlertClosed handler plans the "đã an toàn" notices in this same transaction.</summary>
  private async Task<Result> CloseAsync(Guid userId, Guid alertId, AlertStatus targetStatus, CancellationToken cancellationToken)
  {
    var alert = await alertRepository.GetOwnedAsync(alertId, userId, cancellationToken);
    if (alert is null) return Errors.AlertNotFound;
    var closeResult = alert.Close(targetStatus, AlertResolver.User, timeProvider.GetUtcNow());
    if (closeResult.IsFailure) return closeResult.Error;
    await unitOfWork.SaveChangesAsync(cancellationToken);
    return Result.Success();
  }
}
