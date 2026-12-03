using RoadMate.Application.Weather.DTOs.Responses;

namespace RoadMate.Application.Weather;

public static class WeatherAssessor
{
  public const string HeavyRain = "HEAVY_RAIN", StrongWind = "STRONG_WIND", Thunderstorm = "THUNDERSTORM";

  /// <summary>
  /// Cảnh báo thời tiết xấu trong <see cref="WeatherOptions.LookaheadHours"/> giờ tới (gồm cả hiện tại): mưa to, gió giật mạnh, giông.
  /// Mỗi loại chỉ báo một lần, ở thời điểm sớm nhất.
  /// </summary>
  public static List<WeatherWarningResponse> Assess(WeatherForecast weatherForecast, WeatherOptions weatherOptions, DateTime currentUtcTime)
  {
    var warningsByCode = new Dictionary<string, WeatherWarningResponse>();
    void Add(string warningCode, string message, DateTime occurredAt) => warningsByCode.TryAdd(warningCode, new WeatherWarningResponse(warningCode, message, occurredAt));

    Check(weatherForecast.Current.Time, weatherForecast.Current.PrecipitationMm, weatherForecast.Current.GustKmh, weatherForecast.Current.WeatherCode);
    var currentHourStart = new DateTime(currentUtcTime.Year, currentUtcTime.Month, currentUtcTime.Day, currentUtcTime.Hour, 0, 0, DateTimeKind.Utc);
    foreach (var hourlyEntry in weatherForecast.Hourly.Where(entry => entry.Time >= currentHourStart && entry.Time <= currentUtcTime.AddHours(weatherOptions.LookaheadHours)))
      Check(hourlyEntry.Time, hourlyEntry.PrecipitationMm, hourlyEntry.GustKmh, hourlyEntry.WeatherCode);
    return warningsByCode.Values.OrderBy(warning => warning.At).ToList();

    void Check(DateTime forecastTime, double precipitationMillimeters, double windGustKilometersPerHour, int weatherCode)
    {
      if (precipitationMillimeters >= weatherOptions.HeavyRainMmPerHour) Add(HeavyRain, $"Mưa to khoảng {precipitationMillimeters:0.#} mm/giờ", forecastTime);
      if (windGustKilometersPerHour >= weatherOptions.StrongGustKmh) Add(StrongWind, $"Gió giật mạnh khoảng {windGustKilometersPerHour:0} km/h", forecastTime);
      if (WeatherCodes.IsThunderstorm(weatherCode)) Add(Thunderstorm, $"Dự báo {WeatherCodes.Describe(weatherCode).ToLowerInvariant()}", forecastTime);
    }
  }
}
