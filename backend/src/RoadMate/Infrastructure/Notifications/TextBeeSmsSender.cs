using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Extensions.Options;
using RoadMate.Application.Common;
using RoadMate.Domain.Common;
using RoadMate.Domain.ValueObjects;

namespace RoadMate.Infrastructure.Notifications;

/// <summary>
/// TextBee Android SMS gateway (<c>POST /api/v1/gateway/send-sms</c>, hoặc route theo thiết bị khi Endpoint chứa <c>{deviceId}</c>).
/// Không bao giờ log <c>ApiKey</c> hay nội dung tin; số điện thoại luôn được che.
/// </summary>
public class TextBeeSmsSender(HttpClient httpClient, IOptions<SmsOptions> smsOptions, ILogger<TextBeeSmsSender> logger) : ISmsProvider
{
  private const string DeviceIdPlaceholder = "{deviceId}";
  private const int MaxProviderMessageIdLength = 200;

  public async Task<Result<string>> SendAsync(string phoneNumber, string message, CancellationToken cancellationToken = default)
  {
    var settings = smsOptions.Value.TextBee;
    if (string.IsNullOrWhiteSpace(settings.ApiKey))
      return Error.NotConfigured("SMS_NOT_CONFIGURED", "Chưa cấu hình Sms:TextBee:ApiKey.");
    if (string.IsNullOrWhiteSpace(settings.Endpoint))
      return Error.NotConfigured("SMS_NOT_CONFIGURED", "Chưa cấu hình Sms:TextBee:Endpoint.");

    var endpoint = settings.Endpoint.Trim();
    var usesDevicePlaceholder = endpoint.Contains(DeviceIdPlaceholder, StringComparison.OrdinalIgnoreCase);
    var trimmedDeviceId = settings.DeviceId?.Trim() ?? "";
    if (usesDevicePlaceholder)
    {
      if (string.IsNullOrWhiteSpace(trimmedDeviceId))
        return Error.NotConfigured("SMS_NOT_CONFIGURED", "Sms:TextBee:Endpoint chứa {deviceId} nhưng chưa cấu hình Sms:TextBee:DeviceId.");
      endpoint = endpoint.Replace(DeviceIdPlaceholder, Uri.EscapeDataString(trimmedDeviceId), StringComparison.OrdinalIgnoreCase);
    }

    if (!Uri.TryCreate(endpoint, UriKind.Absolute, out var requestUri) ||
        (requestUri.Scheme != Uri.UriSchemeHttp && requestUri.Scheme != Uri.UriSchemeHttps))
    {
      return Error.NotConfigured("SMS_NOT_CONFIGURED", "Sms:TextBee:Endpoint không phải URL HTTP/HTTPS hợp lệ.");
    }

    var requestPayload = new TextBeeSendSmsRequest(
      Recipients: [phoneNumber],
      Message: message,
      DeviceId: !usesDevicePlaceholder && !string.IsNullOrWhiteSpace(trimmedDeviceId) ? trimmedDeviceId : null,
      SimSlotIndex: settings.SimSlotIndex is >= 0 ? settings.SimSlotIndex : null);

    using var httpRequest = new HttpRequestMessage(HttpMethod.Post, requestUri)
    {
      Content = JsonContent.Create(requestPayload)
    };
    httpRequest.Headers.TryAddWithoutValidation("x-api-key", settings.ApiKey.Trim());

    using var timeoutTokenSource = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
    timeoutTokenSource.CancelAfter(TimeSpan.FromSeconds(Math.Clamp(settings.TimeoutSeconds, 1, 60)));

    try
    {
      using var httpResponse = await httpClient.SendAsync(httpRequest, timeoutTokenSource.Token);
      var rawResponse = await httpResponse.Content.ReadAsStringAsync(timeoutTokenSource.Token);

      if (!httpResponse.IsSuccessStatusCode)
      {
        var errorMessage = ExtractErrorMessage(rawResponse) ?? $"HTTP {(int)httpResponse.StatusCode}";
        logger.LogWarning("TextBee từ chối tin tới {Phone}: HTTP {Status}, {Error}", PhoneNumber.Mask(phoneNumber), (int)httpResponse.StatusCode, errorMessage);
        return Error.External("SMS_FAILED", $"TextBee HTTP {(int)httpResponse.StatusCode}: {errorMessage}");
      }

      if (string.IsNullOrWhiteSpace(rawResponse))
      {
        logger.LogInformation("TextBee chấp nhận tin tới {Phone} (HTTP {Status}, body rỗng)", PhoneNumber.Mask(phoneNumber), (int)httpResponse.StatusCode);
        return "";
      }

      using var jsonDocument = JsonDocument.Parse(rawResponse);
      var responseJson = jsonDocument.RootElement;
      if (IsExplicitFailure(responseJson))
      {
        var errorMessage = ExtractErrorMessage(responseJson) ?? "unknown";
        logger.LogWarning("TextBee trả về thất bại cho {Phone}: {Error}", PhoneNumber.Mask(phoneNumber), errorMessage);
        return Error.External("SMS_FAILED", $"TextBee error: {errorMessage}");
      }

      var smsBatchId = ExtractMessageId(responseJson);
      if (smsBatchId.Length > MaxProviderMessageIdLength)
        smsBatchId = smsBatchId[..MaxProviderMessageIdLength];

      logger.LogInformation("TextBee đã xếp hàng SMS tới {Phone} (BatchId {SmsBatchId})", PhoneNumber.Mask(phoneNumber), smsBatchId);
      return smsBatchId;
    }
    catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
    {
      logger.LogWarning("TextBee timeout khi gửi tới {Phone}", PhoneNumber.Mask(phoneNumber));
      return Error.External("SMS_TIMEOUT", "TextBee phản hồi quá chậm.");
    }
    catch (Exception exception) when (exception is HttpRequestException or JsonException or NotSupportedException)
    {
      logger.LogWarning("TextBee lỗi khi gửi tới {Phone}: {Type}", PhoneNumber.Mask(phoneNumber), exception.GetType().Name);
      return Error.External("SMS_FAILED", "Không gửi được SMS qua TextBee (lỗi kết nối hoặc phản hồi không hợp lệ).");
    }
  }

  private static bool IsExplicitFailure(JsonElement root)
  {
    if (root.GetOrNull("success") is { ValueKind: JsonValueKind.False })
      return true;
    if (root.GetPath("data", "success") is { ValueKind: JsonValueKind.False })
      return true;
    return false;
  }

  private static string ExtractMessageId(JsonElement root) =>
    root.GetPath("data", "smsBatchId") is { ValueKind: JsonValueKind.String } dataBatchId ? dataBatchId.GetString() ?? "" :
    root.GetStringOrNull("smsBatchId") ??
    (root.GetPath("data", "id") is { ValueKind: JsonValueKind.String } dataId ? dataId.GetString() ?? "" :
    root.GetStringOrNull("id") ?? "");

  private static string? ExtractErrorMessage(string rawResponse)
  {
    if (string.IsNullOrWhiteSpace(rawResponse))
      return null;
    try
    {
      using var doc = JsonDocument.Parse(rawResponse);
      return ExtractErrorMessage(doc.RootElement);
    }
    catch (JsonException)
    {
      return null;
    }
  }

  private static string? ExtractErrorMessage(JsonElement root)
  {
    if (ReadMessageOrArray(root, "message") is { } rootMessage)
      return rootMessage;
    if (root.GetStringOrNull("error") is { Length: > 0 } rootError)
      return rootError;
    if (root.GetOrNull("data") is { ValueKind: JsonValueKind.Object } data)
    {
      if (ReadMessageOrArray(data, "error") is { } dataError)
        return dataError;
      if (ReadMessageOrArray(data, "message") is { } dataMessage)
        return dataMessage;
    }
    return null;
  }

  private static string? ReadMessageOrArray(JsonElement obj, string propertyName)
  {
    var element = obj.GetOrNull(propertyName);
    if (element is null)
      return null;
    if (element.Value.ValueKind == JsonValueKind.String)
    {
      var text = element.Value.GetString();
      return string.IsNullOrWhiteSpace(text) ? null : text;
    }
    if (element.Value.ValueKind == JsonValueKind.Array)
    {
      var items = obj.GetStringArray(propertyName);
      return items.Count > 0 ? string.Join("; ", items) : null;
    }
    return null;
  }

  private sealed record TextBeeSendSmsRequest(
    [property: JsonPropertyName("recipients")] string[] Recipients,
    [property: JsonPropertyName("message")] string Message,
    [property: JsonPropertyName("deviceId"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? DeviceId,
    [property: JsonPropertyName("simSlotIndex"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] int? SimSlotIndex);
}
