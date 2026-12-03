using RoadMate.Application.Weather;
using Microsoft.Extensions.Options;
using RoadMate.Application.Weather.Interfaces;

namespace RoadMate.Api.Workers;

/// <summary>Nhắc chủ chuyến khi phía trước có mưa to/gió mạnh/giông.</summary>
public class WeatherWatchWorker(IServiceScopeFactory serviceScopeFactory, ILogger<WeatherWatchWorker> logger, IOptions<WeatherOptions> weatherOptions)
  : PeriodicWorker(serviceScopeFactory, logger)
{
  protected override string Name => nameof(WeatherWatchWorker);
  protected override TimeSpan Interval => TimeSpan.FromMinutes(Math.Max(1, weatherOptions.Value.WatchIntervalMinutes));
  protected override Task RunAsync(IServiceProvider serviceProvider, CancellationToken cancellationToken) =>
    serviceProvider.GetRequiredService<IWeatherWatchService>().RunOnceAsync(cancellationToken);
}
