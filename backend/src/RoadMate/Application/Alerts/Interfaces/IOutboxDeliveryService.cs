namespace RoadMate.Application.Alerts.Interfaces;

/// <summary>Processes a single claimed outbox delivery in its own DI scope (DbContext/change tracker).</summary>
public interface IOutboxDeliveryService
{
  Task ProcessOneAsync(Guid deliveryId, CancellationToken cancellationToken);
  Task MarkFailedAfterErrorAsync(Guid deliveryId, string errorMessage, CancellationToken cancellationToken);
}
