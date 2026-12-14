using RoadMate.Application.Abstractions.Messaging;
using RoadMate.Application.Abstractions.Persistence;
using RoadMate.Domain.Alerts;
using RoadMate.Domain.Common;

namespace RoadMate.Application.Notifications;

/// <summary>Best-effort push to app users (owner reminders, group events). Never throws: a failed push must not break the caller.</summary>
public class PushNotifier(IUserRepository userRepository, IEnumerable<INotificationChannel> notificationChannels, ILogger<PushNotifier> logger) : IPushNotifier
{
  public async Task<int> NotifyUsersAsync(IReadOnlyCollection<Guid> userIds, PushContent pushContent, CancellationToken cancellationToken = default)
  {
    if (userIds.Count == 0) return 0;
    var fcmTokensByUserId = await userRepository.GetFcmTokensAsync(userIds, cancellationToken);
    var sentNotificationCount = 0;
    foreach (var fcmToken in fcmTokensByUserId.Values)
    {
      var sendResult = await NotifyTokenAsync(fcmToken, pushContent, cancellationToken);
      if (sendResult.IsSuccess)
      {
        sentNotificationCount++;
      }
      else if (sendResult.Error.Code == "PUSH_TOKEN_INVALID")
      {
        await userRepository.ClearFcmTokenAsync(fcmToken, cancellationToken);
      }
    }
    if (sentNotificationCount < userIds.Count) logger.LogDebug("Push: {Sent}/{Total} người nhận (thiếu FCM token hoặc gửi lỗi)", sentNotificationCount, userIds.Count);
    return sentNotificationCount;
  }

  public async Task<Result<string>> NotifyTokenAsync(string fcmToken, PushContent pushContent, CancellationToken cancellationToken = default)
  {
    var pushChannel = notificationChannels.FirstOrDefault(channel => channel.Channel == DeliveryChannel.Push);
    if (pushChannel is null) return Error.NotConfigured("PUSH_NOT_CONFIGURED", "Chưa cấu hình kênh push.");
    try { return await pushChannel.SendAsync(new NotificationMessage(fcmToken, pushContent.Title, pushContent.Body, pushContent.Data), cancellationToken); }
    catch (Exception exception) when (exception is not OperationCanceledException || !cancellationToken.IsCancellationRequested) { logger.LogWarning(exception, "Push lỗi không mong đợi"); return Error.External("PUSH_FAILED", "Gửi push lỗi."); }
  }
}
