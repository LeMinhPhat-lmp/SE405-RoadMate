using RoadMate.Application.Abstractions.Maps;
using System.Text.Json;
using RoadMate.Domain.Common;
using RoadMate.Application.Common;
using Microsoft.Extensions.Options;

namespace RoadMate.Infrastructure.Maps;

public class GoongClient(HttpClient httpClient, IOptions<GoongOptions> goongOptions, ILogger<GoongClient> logger) : IMapGateway
{
  private const int MaxAttempts = 2;   // 1 lần thử lại cho lỗi mạng/5xx (GET idempotent)

  public static readonly Error KeyRejected = Error.External("MAP_KEY_REJECTED",
    "Goong từ chối API key (kiểm tra Goong:ApiKey phải là REST API key còn hiệu lực).");
  public static readonly Error QuotaExceeded = new("MAP_QUOTA_EXCEEDED",
    "Đã vượt hạn mức/tần suất gọi Goong, hãy thử lại sau.", ErrorType.TooManyRequests);

  public async Task<Result<JsonElement>> GetAsync(string path, MapQuery mapQuery, CancellationToken cancellationToken)
  {
    var settings = goongOptions.Value;
    if (string.IsNullOrWhiteSpace(settings.ApiKey))
      return Error.NotConfigured("MAP_NOT_CONFIGURED", "Chưa cấu hình Goong:ApiKey (biến môi trường Goong__ApiKey hoặc GOONG_API_KEY trong .env).");

    // URL chứa api_key: KHÔNG được log URL, và message exception cũng không được chứa URL.
    var requestUrl = $"{settings.BaseUrl.TrimEnd('/')}/{path.TrimStart('/')}?{mapQuery.Build()}&api_key={Uri.EscapeDataString(settings.ApiKey.Trim())}";

    for (var attemptNumber = 1; ; attemptNumber++)
    {
      try
      {
        using var httpResponse = await httpClient.GetAsync(requestUrl, cancellationToken);
        if ((int)httpResponse.StatusCode >= 500 && attemptNumber < MaxAttempts) { await Task.Delay(300, cancellationToken); continue; }
        return await ReadAsync(httpResponse, path, cancellationToken);
      }
      catch (HttpRequestException exception) when (attemptNumber < MaxAttempts)
      {
        logger.LogWarning("Goong {Path}: lỗi mạng ({Type}), thử lại.", path, exception.GetType().Name);
        await Task.Delay(300, cancellationToken);
      }
      catch (HttpRequestException exception)
      {
        logger.LogWarning("Goong {Path}: không kết nối được ({Type}).", path, exception.GetType().Name);
        return Error.External("MAP_UNREACHABLE", "Không kết nối được tới Goong.");
      }
      catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
      {
        logger.LogWarning("Goong {Path}: timeout sau {Seconds}s.", path, settings.TimeoutSeconds);
        return Error.External("MAP_TIMEOUT", "Goong phản hồi quá chậm (timeout).");
      }
    }
  }

  private async Task<Result<JsonElement>> ReadAsync(HttpResponseMessage httpResponse, string path, CancellationToken cancellationToken)
  {
    JsonElement? rootElement = null;
    try
    {
      await using var responseStream = await httpResponse.Content.ReadAsStreamAsync(cancellationToken);
      using var jsonDocument = await JsonDocument.ParseAsync(responseStream, cancellationToken: cancellationToken);
      rootElement = jsonDocument.RootElement.Clone();
    }
    catch (JsonException) { /* body không phải JSON, xử lý bên dưới */ }

    var providerStatus = rootElement?.GetStringOrNull("status");
    if (httpResponse.IsSuccessStatusCode)
    {
      if (rootElement is null) return Error.External("MAP_PROVIDER_ERROR", "Goong trả về dữ liệu không phải JSON.");
      var statusError = FromProviderStatus(providerStatus, path);
      return statusError is null ? rootElement.Value : statusError;
    }

    // HTTP lỗi nhưng body vẫn là "không có kết quả" hợp lệ -> để service xử lý như ZERO_RESULTS.
    if (rootElement is not null && providerStatus is "ZERO_RESULTS" or "NOT_FOUND") return rootElement.Value;

    logger.LogWarning("Goong {Path}: HTTP {Status} status={ProviderStatus}.", path, (int)httpResponse.StatusCode, providerStatus ?? "-");
    return FromProviderStatus(providerStatus, path) ?? (int)httpResponse.StatusCode switch
    {
      401 or 403 => KeyRejected,
      429 => QuotaExceeded,
      400 => Error.External("MAP_BAD_REQUEST", "Goong báo yêu cầu không hợp lệ."),
      var statusCode => Error.External("MAP_PROVIDER_ERROR", $"Goong trả về HTTP {statusCode}.")
    };
  }

  /// <summary>Đổi trường "status" của Goong thành Error; null nếu OK hoặc "không có kết quả" (service tự xử lý).</summary>
  private Error? FromProviderStatus(string? providerStatus, string path)
  {
    switch (providerStatus?.ToUpperInvariant())
    {
      case null or "" or "OK" or "ZERO_RESULTS" or "NOT_FOUND": return null;
      case "REQUEST_DENIED" or "INVALID_KEY" or "UNAUTHORIZED" or "FORBIDDEN": return KeyRejected;
      case "OVER_QUERY_LIMIT" or "OVER_DAILY_LIMIT" or "RESOURCE_EXHAUSTED" or "TOO_MANY_REQUESTS": return QuotaExceeded;
      case "INVALID_REQUEST": return Error.External("MAP_BAD_REQUEST", "Goong báo yêu cầu không hợp lệ (INVALID_REQUEST).");
      default:
        logger.LogWarning("Goong {Path}: status lạ {Status}.", path, providerStatus);
        return Error.External("MAP_PROVIDER_ERROR", $"Goong trả về trạng thái {providerStatus}.");
    }
  }
}
