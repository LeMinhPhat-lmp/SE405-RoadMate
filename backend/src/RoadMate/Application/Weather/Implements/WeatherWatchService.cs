using System.Globalization;
using Microsoft.Extensions.Options;
using RoadMate.Application.Abstractions.Messaging;
using RoadMate.Application.Abstractions.Persistence;
using RoadMate.Application.Weather.Interfaces;
using RoadMate.Domain.Common;
using RoadMate.Domain.Trips;

namespace RoadMate.Application.Weather.Implements;

/// <summary>
/// Each cycle, for every active trip with a live position: pick the nearest ≤ WatchMaxPoints stops ahead within WatchLookaheadKm;
/// when the forecast is bad send ONE push to the owner. Repeats are suppressed by an in-memory cooldown per (trip, grid cell).
/// </summary>
public class WeatherWatchService(ITripRepository tripRepository, IWeatherService weatherService, IPushNotifier pushNotifier, IDistributedLock distributedLock, ICooldown cooldown,
  IOptions<WeatherOptions> weatherOptions, TimeProvider timeProvider, ILogger<WeatherWatchService> logger) : IWeatherWatchService
{
  public Task RunOnceAsync(CancellationToken cancellationToken) =>
    distributedLock.TryRunWithLockAsync("monitor:weather", async lockCancellationToken =>
    {
      foreach (var trip in await tripRepository.ListActiveForMonitoringAsync(lockCancellationToken))
      {
        try { await CheckTripAsync(trip, lockCancellationToken); }
        catch (Exception exception) when (exception is not OperationCanceledException || !lockCancellationToken.IsCancellationRequested) { logger.LogError(exception, "Theo dõi thời tiết chuyến {TripId} lỗi, bỏ qua", trip.Id); }
      }
    }, cancellationToken);

  private async Task CheckTripAsync(Trip trip, CancellationToken cancellationToken)
  {
    if (trip.Live is not { } tripLive) return;
    var settings = weatherOptions.Value;
    var currentUtcTime = timeProvider.GetUtcNow().UtcDateTime;
    var upcomingStops = trip.Waypoints.Select(waypoint => (waypoint.Name, waypoint.Lat, waypoint.Lng))
      .Append((Name: trip.DestName, Lat: trip.DestLat, Lng: trip.DestLng))
      .Select(stop => (stop.Name, stop.Lat, stop.Lng, DistanceMeters: Geo.HaversineMeters(tripLive.Lat, tripLive.Lng, stop.Lat, stop.Lng)))
      .Where(stop => stop.DistanceMeters > settings.WatchArrivedMeters && stop.DistanceMeters <= settings.WatchLookaheadKm * 1000)
      .OrderBy(stop => stop.DistanceMeters).Take(settings.WatchMaxPoints).ToList();

    var warningSummaries = new List<string>();
    var warningCodes = new HashSet<string>();
    foreach (var upcomingStop in upcomingStops)
    {
      var forecastResult = await weatherService.GetForecastAsync(upcomingStop.Lat, upcomingStop.Lng, cancellationToken);
      if (forecastResult.IsFailure) { logger.LogDebug("Bỏ qua điểm {Point} của chuyến {TripId}: {Code}", upcomingStop.Name, trip.Id, forecastResult.Error.Code); continue; }
      var weatherWarnings = WeatherAssessor.Assess(forecastResult.Value, settings, currentUtcTime);
      if (weatherWarnings.Count == 0) continue;
      var cooldownKey = $"wx-warn:{trip.Id}:{Math.Round(upcomingStop.Lat, 1).ToString("F1", CultureInfo.InvariantCulture)}:{Math.Round(upcomingStop.Lng, 1).ToString("F1", CultureInfo.InvariantCulture)}";
      if (!cooldown.TryAcquire(cooldownKey, TimeSpan.FromMinutes(settings.NotifyCooldownMinutes))) continue;
      warningSummaries.Add($"Gần {upcomingStop.Name}: {string.Join("; ", weatherWarnings.Select(warning => $"{warning.Message.ToLowerInvariant()} (khoảng {warning.At.AddHours(7):HH:mm})"))}");
      foreach (var warning in weatherWarnings) warningCodes.Add(warning.Code);
    }
    if (warningSummaries.Count == 0) return;

    var sentNotificationCount = await pushNotifier.NotifyUsersAsync([trip.OwnerId], new PushContent("RoadMate: thời tiết xấu phía trước",
      string.Join(" ", warningSummaries) + " Hãy cân nhắc dừng nghỉ hoặc đổi tuyến.",
      new Dictionary<string, string> { ["type"] = "weather_warning", ["tripId"] = trip.Id.ToString(), ["codes"] = string.Join(",", warningCodes) }), cancellationToken);
    logger.LogInformation("Cảnh báo thời tiết cho chuyến {TripId} ({Codes}): đã push {Sent}", trip.Id, string.Join(",", warningCodes), sentNotificationCount);
  }
}
