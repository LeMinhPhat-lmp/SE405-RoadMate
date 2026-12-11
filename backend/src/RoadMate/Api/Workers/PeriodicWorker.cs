namespace RoadMate.Api.Workers;

/// <summary>
/// Khung chung cho job nền chạy định kỳ: mỗi lần chạy có DI scope riêng, lỗi của một lần chạy chỉ được log và
/// không làm worker chết. Chạy trong tiến trình API (chỉ an toàn với MỘT instance, xem docs/V3_NOTES.md).
/// </summary>
public abstract class PeriodicWorker(IServiceScopeFactory serviceScopeFactory, ILogger logger) : BackgroundService
{
  protected abstract string Name { get; }
  protected abstract TimeSpan Interval { get; }
  protected abstract Task RunAsync(IServiceProvider serviceProvider, CancellationToken cancellationToken);

  protected override async Task ExecuteAsync(CancellationToken stoppingToken)
  {
    logger.LogInformation("Worker {Worker} khởi động, chu kỳ {Interval}", Name, Interval);
    using var periodicTimer = new PeriodicTimer(Interval);
    try
    {
      do { await TickAsync(stoppingToken); }
      while (await periodicTimer.WaitForNextTickAsync(stoppingToken));
    }
    catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { /* tắt app */ }
    logger.LogInformation("Worker {Worker} đã dừng", Name);
  }

  private async Task TickAsync(CancellationToken cancellationToken)
  {
    try
    {
      using var serviceScope = serviceScopeFactory.CreateScope();
      await RunAsync(serviceScope.ServiceProvider, cancellationToken);
    }
    catch (Exception exception) when (exception is not OperationCanceledException || !cancellationToken.IsCancellationRequested)
    {
      logger.LogError(exception, "Worker {Worker} lỗi ở lần chạy này, sẽ thử lại ở chu kỳ sau", Name);
    }
  }
}
