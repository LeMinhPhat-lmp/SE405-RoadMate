using RoadMate.Application.Abstractions.Persistence;
using RoadMate.Application.Alerts.Interfaces;
using RoadMate.Application.Common;
using RoadMate.Application.Tracking.DTOs.Responses;
using RoadMate.Domain.Common;

namespace RoadMate.Application.Alerts.Implements;

/// <summary>A relative says "I reached them": stops repeats for THAT contact only; the alert stays open until the owner (or a system rule) closes it.</summary>
public class AlertAckService(IAlertAckRepository alertAckRepository, IUnitOfWork unitOfWork, TimeProvider timeProvider) : IAlertAckService
{
  public async Task<Result<AckPreviewResponse>> PreviewAsync(string token, CancellationToken cancellationToken)
  {
    var ack = await alertAckRepository.GetByTokenAsync(token, cancellationToken);
    var now = timeProvider.GetUtcNow();
    if (ack?.Alert is not { IsOpen: true } alert || now >= ack.ExpiresAt) return Errors.AckInvalid;

    // Never disclose the trip token or route. Fall back to the coordinates already sent in the SMS.
    var live = alert.Trip is { LiveShare: true, TrackingToken: not null, Live: { } fix } trip
      && (trip.TrackingExpiresAt is null || trip.TrackingExpiresAt > now)
      && fix.ReportedAt >= alert.CreatedAt ? fix : null;
    return new AckPreviewResponse(NameFormatter.Abbreviate(alert.User?.Name), EnumWire.ToWire(alert.Type),
      live?.Lat ?? alert.Lat, live?.Lng ?? alert.Lng, alert.CreatedAt, live?.ReportedAt, ack.AckedAt);
  }

  public async Task<Result<AckResultResponse>> AckAsync(string token, CancellationToken cancellationToken)
  {
    var alertAck = await alertAckRepository.GetByTokenAsync(token, cancellationToken);
    if (alertAck?.Alert is null) return Errors.AckInvalid;
    var acknowledgeResult = alertAck.Acknowledge(timeProvider.GetUtcNow(), alertAck.Alert.IsOpen);
    if (acknowledgeResult.IsFailure) return acknowledgeResult.Error;
    await unitOfWork.SaveChangesAsync(cancellationToken);
    return new AckResultResponse(NameFormatter.Abbreviate(alertAck.Alert.User?.Name), EnumWire.ToWire(alertAck.Alert.Type), EnumWire.ToWire(alertAck.Alert.Status), alertAck.AckedAt.ToWire()!.Value);
  }
}
