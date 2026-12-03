using Microsoft.Extensions.Options;
using RoadMate.Application.Alerts;
using RoadMate.Application.Alerts.Interfaces;

namespace RoadMate.Api.Workers;

/// <summary>Sends queued notifications (the outbox). Several instances are safe: rows are claimed with FOR UPDATE SKIP LOCKED.</summary>
public class OutboxWorker(IServiceScopeFactory serviceScopeFactory, ILogger<OutboxWorker> logger, IOptions<AlertOptions> alertOptions) : PeriodicWorker(serviceScopeFactory, logger)
{
  private readonly string _workerId = WorkerIdentity.New("outbox");
  protected override string Name => nameof(OutboxWorker);
  protected override TimeSpan Interval => TimeSpan.FromSeconds(Math.Max(2, Math.Min(5, alertOptions.Value.WorkerPollSeconds)));
  protected override Task RunAsync(IServiceProvider serviceProvider, CancellationToken cancellationToken) =>
    serviceProvider.GetRequiredService<IOutboxProcessor>().ProcessBatchAsync(_workerId, cancellationToken);
}
