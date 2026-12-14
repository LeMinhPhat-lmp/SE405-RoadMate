using FirebaseAdmin.Messaging;
using RoadMate.Domain.Common;

namespace RoadMate.Infrastructure.Notifications;

public class FcmPushSender(ILogger<FcmPushSender> logger) : IPushProvider
{
  /// <summary>Notification channel khai báo ở app Flutter (độ ưu tiên cao, âm khẩn cấp). Chỉ dùng cho push cảnh báo.</summary>
  public const string EmergencyChannelId = "roadmate_emergency";

  public async Task<Result<string>> SendAsync(string fcmToken, string title, string body, IDictionary<string, string>? payloadData = null, CancellationToken cancellationToken = default)
  {
    var isAlert = payloadData is not null && payloadData.TryGetValue("type", out var notificationType) && notificationType == "alert";
    try
    {
      var message = new Message
      {
        Token = fcmToken,
        Notification = new Notification { Title = title, Body = body },
        Data = payloadData is null ? null : new Dictionary<string, string>(payloadData),
        Android = new AndroidConfig
        {
          Priority = Priority.High,
          Notification = isAlert ? new AndroidNotification { ChannelId = EmergencyChannelId } : null
        }
      };
      return await FirebaseMessaging.DefaultInstance.SendAsync(message, cancellationToken);
    }
    catch (FirebaseMessagingException exception)
    {
      logger.LogWarning("FCM từ chối push: {ErrorCode}/{MessagingErrorCode}", exception.ErrorCode, exception.MessagingErrorCode);
      if (exception.MessagingErrorCode is MessagingErrorCode.Unregistered or MessagingErrorCode.InvalidArgument)
      {
        return Error.Validation("PUSH_TOKEN_INVALID", $"FCM token không hợp lệ ({exception.MessagingErrorCode}).");
      }
      return Error.External("PUSH_FAILED", $"FCM: {exception.MessagingErrorCode?.ToString() ?? exception.ErrorCode.ToString()}");
    }
    catch (HttpRequestException exception)
    {
      logger.LogWarning(exception, "FCM gặp lỗi kết nối khi gửi push");
      return Error.External("PUSH_FAILED", "FCM: lỗi kết nối.");
    }
    catch (OperationCanceledException exception) when (!cancellationToken.IsCancellationRequested)
    {
      logger.LogWarning(exception, "FCM quá thời gian chờ khi gửi push");
      return Error.External("PUSH_FAILED", "FCM: quá thời gian chờ.");
    }
  }
}
