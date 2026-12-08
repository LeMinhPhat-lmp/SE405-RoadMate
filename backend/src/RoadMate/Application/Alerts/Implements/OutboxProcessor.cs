using Microsoft.Extensions.Options;
using RoadMate.Application.Abstractions.Messaging;
using RoadMate.Application.Abstractions.Persistence;
using RoadMate.Application.Alerts.Interfaces;

namespace RoadMate.Application.Alerts.Implements;

/// <summary>
/// At-least-once delivery with per-row retry (15 s / 30 s / 60 s, then Failed). Claims IDs atomically and processes each
/// delivery in its OWN scope so an unexpected error on one row never detaches or poisons the rest of the batch.
/// </summary>
public class OutboxProcessor(
  INotificationDeliveryRepository notificationDeliveryRepository,
  IIsolatedExecutor isolatedExecutor,
  IOptions<AlertOptions> alertOptions,
  TimeProvider timeProvider,
  ILogger<OutboxProcessor> logger) : IOutboxProcessor
{
  public async Task<int> ProcessBatchAsync(string workerId, CancellationToken cancellationToken)
  {
    var settings = alertOptions.Value;
    var claimedDeliveryIds = await notificationDeliveryRepository.ClaimDueAsync(
      workerId,
      timeProvider.GetUtcNow(),
      TimeSpan.FromSeconds(settings.DeliveryLeaseSeconds),
      settings.DeliveryBatchSize,
      settings.DeliveryMaxAttempts,
      cancellationToken);

    foreach (var deliveryId in claimedDeliveryIds)
    {
      try
      {
        await isolatedExecutor.RunAsync<IOutboxDeliveryService>(
          deliveryService => deliveryService.ProcessOneAsync(deliveryId, cancellationToken),
          cancellationToken);
      }
      catch (Exception exception) when (exception is not OperationCanceledException || !cancellationToken.IsCancellationRequested)
      {
        logger.LogError(exception, "Gửi thông báo {DeliveryId} lỗi không mong đợi", deliveryId);
        await TryMarkFailedAfterErrorAsync(deliveryId, exception.Message, cancellationToken);
      }
    }

    return claimedDeliveryIds.Count;
  }

  private async Task TryMarkFailedAfterErrorAsync(Guid deliveryId, string errorMessage, CancellationToken cancellationToken)
  {
    try
    {
      await isolatedExecutor.RunAsync<IOutboxDeliveryService>(
        deliveryService => deliveryService.MarkFailedAfterErrorAsync(deliveryId, errorMessage, cancellationToken),
        cancellationToken);
    }
    catch (Exception exception) when (exception is not OperationCanceledException || !cancellationToken.IsCancellationRequested)
    {
      logger.LogWarning(exception, "Không ghi nhận được lỗi cho lượt gửi {DeliveryId}, sẽ xử lý khi hết hạn khoá", deliveryId);
    }
  }
}
