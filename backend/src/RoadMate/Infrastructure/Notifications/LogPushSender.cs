using Microsoft.Extensions.Hosting;
using RoadMate.Domain.Common;

namespace RoadMate.Infrastructure.Notifications;

/// <summary>Dùng khi chưa nạp được Firebase credential: ở dev chỉ ghi log (ẩn PII body), ở non-Dev trả lỗi cấu hình thay vì giả vờ thành công.</summary>
public class LogPushSender(ILogger<LogPushSender> logger, IHostEnvironment? hostEnvironment = null) : IPushProvider
{
  public Task<Result<string>> SendAsync(string fcmToken, string title, string body, IDictionary<string, string>? payloadData = null, CancellationToken cancellationToken = default)
  {
    if (hostEnvironment is not null && !hostEnvironment.IsDevelopment())
    {
      logger.LogError("[PUSH-LOG] Từ chối giả lập gửi push ở môi trường {Environment} (thiếu Firebase:CredentialPath).", hostEnvironment.EnvironmentName);
      return Task.FromResult<Result<string>>(Error.NotConfigured("PUSH_NOT_CONFIGURED", "Chưa cấu hình Firebase Admin cho môi trường production."));
    }

    logger.LogWarning("[PUSH-LOG] title={Title} bodyLength={BodyLength}", title, body?.Length ?? 0);
    return Task.FromResult(Result.Success("log-push"));
  }
}
