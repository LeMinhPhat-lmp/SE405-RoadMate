using RoadMate.Application.Abstractions.Persistence;
using RoadMate.Application.Alerts.Interfaces;
using RoadMate.Application.Common;
using RoadMate.Application.Tracking.DTOs.Responses;
using RoadMate.Domain.Common;

namespace RoadMate.Application.Alerts.Implements;

/// <summary>A relative says "I reached them": stops repeats for THAT contact only; the alert stays open until the owner (or a system rule) closes it.</summary>
public class AlertAckService(IAlertAckRepository alertAckRepository, IUnitOfWork unitOfWork, TimeProvider timeProvider) : IAlertAckService
{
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
