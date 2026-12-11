using System.Text.Json;
using RoadMate.Domain.Common;
using RoadMate.Application.Common;
using RoadMate.Application.Weather.DTOs.Responses;

namespace RoadMate.Application.Weather;

/// <summary>Phân tích JSON Open-Meteo (hàm thuần, thiếu field thì dùng 0 thay vì ném exception).</summary>
public static class WeatherParser
{
  private const double MinUnixSeconds = -62_135_596_800;
  private const double MaxUnixSeconds = 253_402_300_799;

  public static Result<WeatherForecast> Parse(JsonElement rootElement, DateTime fallbackCurrentTime)
  {
    if (rootElement.GetOrNull("current") is not { } currentElement)
      return Error.External("WEATHER_PROVIDER_ERROR", "Dịch vụ thời tiết không trả dữ liệu hiện tại.");

    var currentWeatherCode = (int)(currentElement.GetDoubleOrNull("weather_code") ?? 0);
    var currentWeather = new WeatherNowResponse(
      currentElement.GetDoubleOrNull("time") is { } currentTimestampSeconds ? FromUnix(currentTimestampSeconds, fallbackCurrentTime) : fallbackCurrentTime,
      currentElement.GetDoubleOrNull("temperature_2m") ?? 0, currentElement.GetDoubleOrNull("precipitation") ?? 0, currentWeatherCode, WeatherCodes.Describe(currentWeatherCode),
      currentElement.GetDoubleOrNull("wind_speed_10m") ?? 0, currentElement.GetDoubleOrNull("wind_gusts_10m") ?? 0);

    var hourlyForecasts = new List<WeatherHourResponse>();
    if (rootElement.GetOrNull("hourly") is { } hourlyElement)
    {
      var timestamps = Numbers(hourlyElement, "time");
      var temperatures = Numbers(hourlyElement, "temperature_2m");
      var precipitations = Numbers(hourlyElement, "precipitation");
      var weatherCodes = Numbers(hourlyElement, "weather_code");
      var windGusts = Numbers(hourlyElement, "wind_gusts_10m");
      for (var hourIndex = 0; hourIndex < timestamps.Count; hourIndex++)
      {
        if (timestamps[hourIndex] is not { } timestampSeconds) continue;
        var hourlyWeatherCode = (int)(At(weatherCodes, hourIndex) ?? 0);
        hourlyForecasts.Add(new WeatherHourResponse(FromUnix(timestampSeconds, fallbackCurrentTime), At(temperatures, hourIndex) ?? 0, At(precipitations, hourIndex) ?? 0, hourlyWeatherCode, WeatherCodes.Describe(hourlyWeatherCode), At(windGusts, hourIndex) ?? 0));
      }
    }
    return new WeatherForecast(currentWeather, hourlyForecasts.OrderBy(hourlyEntry => hourlyEntry.Time).ToList());
  }

  private static DateTime FromUnix(double unixSeconds, DateTime fallbackCurrentTime)
  {
    if (!double.IsFinite(unixSeconds) || unixSeconds < MinUnixSeconds || unixSeconds > MaxUnixSeconds)
    {
      return fallbackCurrentTime;
    }
    return DateTimeOffset.FromUnixTimeSeconds((long)unixSeconds).UtcDateTime;
  }

  private static double? At(List<double?> values, int index) => index < values.Count ? values[index] : null;

  /// <summary>Mảng số của property; phần tử null/sai kiểu -> null.</summary>
  private static List<double?> Numbers(JsonElement parentElement, string propertyName) =>
    parentElement.GetArray(propertyName).Select(jsonElement => jsonElement.ValueKind == JsonValueKind.Number && jsonElement.TryGetDouble(out var numberValue) ? (double?)numberValue : null).ToList();
}
