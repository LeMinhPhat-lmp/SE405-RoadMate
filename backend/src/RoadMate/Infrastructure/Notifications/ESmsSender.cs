using RoadMate.Domain.ValueObjects;
using System.Text.Json;
using RoadMate.Domain.Common;
using RoadMate.Application.Common;
using Microsoft.Extensions.Options;

namespace RoadMate.Infrastructure.Notifications;

/// <summary>
/// eSMS.vn. CHƯA KIỂM CHỨNG với tài khoản thật: mã thành công đang giả định là CodeResult = "100"
/// (xem docs/V3_NOTES.md). Không bao giờ log ApiKey/SecretKey hay nội dung tin; số điện thoại luôn được che.
/// </summary>
public class ESmsSender(HttpClient httpClient, IOptions<SmsOptions> smsOptions, ILogger<ESmsSender> logger) : ISmsProvider
{
  public async Task<Result<string>> SendAsync(string phoneNumber, string message, CancellationToken cancellationToken = default)
  {
    var settings = smsOptions.Value.ESms;
    var localPhoneNumber = phoneNumber.StartsWith("+84") ? "0" + phoneNumber[3..] : phoneNumber;
    var requestPayload = new
    {
      ApiKey = settings.ApiKey,
      SecretKey = settings.SecretKey,
      Phone = localPhoneNumber,
      Content = message,
      SmsType = settings.SmsType,
      Brandname = settings.Brandname,
      IsUnicode = "0",
      Sandbox = settings.Sandbox ? "1" : "0"
    };

    using var timeoutTokenSource = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
    timeoutTokenSource.CancelAfter(TimeSpan.FromSeconds(Math.Clamp(settings.TimeoutSeconds, 1, 60)));
    try
    {
      using var httpResponse = await httpClient.PostAsJsonAsync(settings.Endpoint, requestPayload, timeoutTokenSource.Token);
      var responseJson = await httpResponse.Content.ReadFromJsonAsync<JsonElement>(cancellationToken: timeoutTokenSource.Token);
      var resultCode = responseJson.GetStringOrNull("CodeResult");
      if (resultCode == "100")
      {
        var smsId = responseJson.GetStringOrNull("SMSID") ?? "";
        logger.LogInformation("eSMS gửi thành công tới {Phone} (SMSID {SmsId})", PhoneNumber.Mask(phoneNumber), smsId);
        return smsId;
      }
      var errorMessage = responseJson.GetStringOrNull("ErrorMessage") ?? "unknown";
      logger.LogWarning("eSMS từ chối tin tới {Phone}: HTTP {Status}, code {Code}, {Error}", PhoneNumber.Mask(phoneNumber), (int)httpResponse.StatusCode, resultCode, errorMessage);
      return Error.External("SMS_FAILED", $"eSMS code={resultCode}: {errorMessage}");
    }
    catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
    {
      logger.LogWarning("eSMS timeout khi gửi tới {Phone}", PhoneNumber.Mask(phoneNumber));
      return Error.External("SMS_TIMEOUT", "eSMS phản hồi quá chậm.");
    }
    catch (Exception exception) when (exception is HttpRequestException or JsonException)
    {
      logger.LogWarning("eSMS lỗi khi gửi tới {Phone}: {Type}", PhoneNumber.Mask(phoneNumber), exception.GetType().Name);
      return Error.External("SMS_FAILED", "Không gửi được SMS (lỗi kết nối hoặc phản hồi không hợp lệ).");
    }
  }
}
