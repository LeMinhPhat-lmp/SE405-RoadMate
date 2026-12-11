using System.Text.RegularExpressions;
using Microsoft.Extensions.Hosting;
using RoadMate.Domain.ValueObjects;
using RoadMate.Domain.Common;

namespace RoadMate.Infrastructure.Notifications;

/// <summary>Mặc định (dev): chỉ ghi log (ẩn token xác nhận/theo dõi), KHÔNG gửi SMS thật. Ở non-Dev trả lỗi cấu hình thay vì giả vờ thành công.</summary>
public partial class LogSmsSender(ILogger<LogSmsSender> logger, IHostEnvironment? hostEnvironment = null) : ISmsProvider
{
  [GeneratedRegex(@"(/(?:ack|track)/)[^\s]+", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
  private static partial Regex SensitiveTokenPathRegex();

  public Task<Result<string>> SendAsync(string phoneNumber, string message, CancellationToken cancellationToken = default)
  {
    if (hostEnvironment is not null && !hostEnvironment.IsDevelopment())
    {
      logger.LogError("[SMS-LOG] Từ chối giả lập gửi SMS ở môi trường {Environment} (Sms:Provider=log).", hostEnvironment.EnvironmentName);
      return Task.FromResult<Result<string>>(Error.NotConfigured("SMS_NOT_CONFIGURED", "Chưa cấu hình nhà cung cấp SMS cho môi trường production."));
    }

    var redactedMessage = SensitiveTokenPathRegex().Replace(message ?? string.Empty, "$1***");
    logger.LogWarning("[SMS-LOG] to {Phone}: {Message}", PhoneNumber.Mask(phoneNumber), redactedMessage);
    return Task.FromResult(Result.Success("log-" + Guid.NewGuid().ToString("N")[..8]));
  }
}
