using System.Globalization;
using Microsoft.Extensions.Caching.Memory;
using RoadMate.Domain.Common;
using RoadMate.Application.Abstractions.Persistence;
using RoadMate.Application.Abstractions.Weather;
using RoadMate.Application.Maps;
using Microsoft.Extensions.Options;
using RoadMate.Application.Weather.DTOs.Responses;
using RoadMate.Application.Weather.Interfaces;

namespace RoadMate.Application.Weather.Implements;

public class WeatherService(IWeatherClient weatherClient, IMemoryCache memoryCache, IOptions<WeatherOptions> weatherOptions, ITripRepository tripRepository,
  TimeProvider timeProvider, ILogger<WeatherService> logger) : IWeatherService
{
  public async Task<Result<WeatherForecast>> GetForecastAsync(double latitude, double longitude, CancellationToken cancellationToken)
  {
    if (!Geo.ValidLatLng(latitude, longitude)) return Errors.InvalidLocation;
    var settings = weatherOptions.Value;
    var (gridLatitude, gridLongitude) = (Snap(latitude, settings.GridDegrees), Snap(longitude, settings.GridDegrees));
    var cacheKey = $"wx:{gridLatitude.ToString("F2", CultureInfo.InvariantCulture)}:{gridLongitude.ToString("F2", CultureInfo.InvariantCulture)}";

    return await memoryCache.GetOrAddAsync(cacheKey, TimeSpan.FromMinutes(settings.CacheMinutes), async () =>
    {
      var forecastResponseResult = await weatherClient.GetForecastAsync(gridLatitude, gridLongitude, cancellationToken);
      return forecastResponseResult.IsFailure ? forecastResponseResult.Error : WeatherParser.Parse(forecastResponseResult.Value, timeProvider.GetUtcNow().UtcDateTime);
    });
  }

  public async Task<Result<WeatherResponse>> GetAsync(double latitude, double longitude, CancellationToken cancellationToken)
  {
    var forecastResult = await GetForecastAsync(latitude, longitude, cancellationToken);
    return forecastResult.IsFailure ? forecastResult.Error : ToDto(latitude, longitude, forecastResult.Value);
  }

  public async Task<Result<TripWeatherResponse>> GetForTripAsync(Guid userId, Guid tripId, CancellationToken cancellationToken)
  {
    var trip = await tripRepository.GetOwnedWithDetailsAsync(tripId, userId, cancellationToken);
    if (trip is null) return Errors.TripNotFound;

    var routePoints = new List<(string Name, string Kind, double Lat, double Lng)> { (trip.OriginName, "origin", trip.OriginLat, trip.OriginLng) };
    routePoints.AddRange(trip.Waypoints.OrderBy(waypoint => waypoint.Seq).Select(waypoint => (waypoint.Name, "waypoint", waypoint.Lat, waypoint.Lng)));
    routePoints.Add((trip.DestName, "destination", trip.DestLat, trip.DestLng));

    using var concurrencySemaphore = new SemaphoreSlim(Math.Max(1, weatherOptions.Value.MaxParallelRequests));
    var pointWeatherResults = await Task.WhenAll(routePoints.Select(async routePoint =>
    {
      await concurrencySemaphore.WaitAsync(cancellationToken);
      try { return (Point: routePoint, Result: await GetAsync(routePoint.Lat, routePoint.Lng, cancellationToken)); }
      finally { concurrencySemaphore.Release(); }
    }));

    var successfulPoints = pointWeatherResults.Where(pointResult => pointResult.Result.IsSuccess).Select(pointResult => new TripWeatherPointResponse(pointResult.Point.Name, pointResult.Point.Kind, pointResult.Result.Value)).ToList();
    var failedCount = pointWeatherResults.Length - successfulPoints.Count;
    if (successfulPoints.Count == 0) return pointWeatherResults[0].Result.Error;      // không điểm nào lấy được -> báo lỗi của nhà cung cấp
    if (failedCount > 0) logger.LogWarning("Thời tiết chuyến {TripId}: {Failed}/{Total} điểm không lấy được", tripId, failedCount, pointWeatherResults.Length);
    return new TripWeatherResponse(trip.Id, successfulPoints, failedCount);
  }

  private WeatherResponse ToDto(double latitude, double longitude, WeatherForecast weatherForecast)
  {
    var settings = weatherOptions.Value;
    var currentUtcTime = timeProvider.GetUtcNow().UtcDateTime;
    var currentHourStart = new DateTime(currentUtcTime.Year, currentUtcTime.Month, currentUtcTime.Day, currentUtcTime.Hour, 0, 0, DateTimeKind.Utc);
    var upcomingHourlyForecasts = weatherForecast.Hourly.Where(hourlyEntry => hourlyEntry.Time >= currentHourStart).Take(Math.Clamp(settings.ForecastHours, 1, 48)).ToList();
    return new WeatherResponse(latitude, longitude, weatherForecast.Current, upcomingHourlyForecasts, WeatherAssessor.Assess(weatherForecast, settings, currentUtcTime));
  }

  /// <summary>Làm tròn tới ô lưới gần nhất để nhiều điểm gần nhau dùng chung một dự báo.</summary>
  private static double Snap(double coordinate, double gridDegrees) => gridDegrees <= 0 ? coordinate : Math.Round(coordinate / gridDegrees, MidpointRounding.AwayFromZero) * gridDegrees;
}
