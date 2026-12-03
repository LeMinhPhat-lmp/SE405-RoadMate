using System.Text.Json;
using RoadMate.Domain.Common;
using RoadMate.Application.Abstractions.Weather;
using RoadMate.Application.Common;
using RoadMate.Application.Weather;
using Microsoft.Extensions.Options;

namespace RoadMate.Infrastructure.Weather;

public class OpenMeteoClient(HttpClient httpClient, IOptions<WeatherOptions> weatherOptions, ILogger<OpenMeteoClient> logger) : IWeatherClient
{
  private const int MaxAttempts = 2;   // 1 lần thử lại cho lỗi mạng/5xx (GET idempotent)

  public async Task<Result<JsonElement>> GetForecastAsync(double latitude, double longitude, CancellationToken cancellationToken)
  {
    var settings = weatherOptions.Value;
    // timeformat=unixtime + timezone=UTC: mọi mốc thời gian là epoch giây, không phụ thuộc múi giờ địa phương.
    var requestUrl = $"{settings.BaseUrl.TrimEnd('/')}/v1/forecast?latitude={latitude.ToCoordinate()}&longitude={longitude.ToCoordinate()}" +
      "&current=temperature_2m,precipitation,weather_code,wind_speed_10m,wind_gusts_10m" +
      "&hourly=temperature_2m,precipitation,weather_code,wind_gusts_10m" +
      "&forecast_days=2&timezone=UTC&timeformat=unixtime";

    for (var attemptNumber = 1; ; attemptNumber++)
    {
      try
      {
        using var httpResponse = await httpClient.GetAsync(requestUrl, cancellationToken);
        if ((int)httpResponse.StatusCode >= 500 && attemptNumber < MaxAttempts) { await Task.Delay(300, cancellationToken); continue; }
        return await ReadAsync(httpResponse, cancellationToken);
      }
      catch (HttpRequestException exception) when (attemptNumber < MaxAttempts)
      {
        logger.LogWarning("Open-Meteo: lỗi mạng ({Type}), thử lại.", exception.GetType().Name);
        await Task.Delay(300, cancellationToken);
      }
      catch (HttpRequestException exception)
      {
        logger.LogWarning("Open-Meteo: không kết nối được ({Type}).", exception.GetType().Name);
        return Error.External("WEATHER_UNREACHABLE", "Không kết nối được tới dịch vụ thời tiết.");
      }
      catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
      {
        logger.LogWarning("Open-Meteo: timeout sau {Seconds}s.", settings.TimeoutSeconds);
        return Error.External("WEATHER_TIMEOUT", "Dịch vụ thời tiết phản hồi quá chậm (timeout).");
      }
    }
  }

  private async Task<Result<JsonElement>> ReadAsync(HttpResponseMessage httpResponse, CancellationToken cancellationToken)
  {
    JsonElement? rootElement = null;
    try
    {
      await using var responseStream = await httpResponse.Content.ReadAsStreamAsync(cancellationToken);
      using var jsonDocument = await JsonDocument.ParseAsync(responseStream, cancellationToken: cancellationToken);
      rootElement = jsonDocument.RootElement.Clone();
    }
    catch (JsonException) { /* body không phải JSON, xử lý bên dưới */ }

    if (httpResponse.IsSuccessStatusCode)
      return rootElement is null ? Error.External("WEATHER_PROVIDER_ERROR", "Dịch vụ thời tiết trả về dữ liệu không phải JSON.") : rootElement.Value;

    var failureReason = rootElement?.GetStringOrNull("reason");
    logger.LogWarning("Open-Meteo: HTTP {Status}, reason {Reason}", (int)httpResponse.StatusCode, failureReason ?? "-");
    return (int)httpResponse.StatusCode switch
    {
      429 => Error.TooManyRequests("WEATHER_QUOTA_EXCEEDED", "Đã vượt hạn mức gọi dịch vụ thời tiết, hãy thử lại sau."),
      400 => Error.External("WEATHER_BAD_REQUEST", "Dịch vụ thời tiết báo yêu cầu không hợp lệ."),
      var statusCode => Error.External("WEATHER_PROVIDER_ERROR", $"Dịch vụ thời tiết trả về HTTP {statusCode}.")
    };
  }
}
