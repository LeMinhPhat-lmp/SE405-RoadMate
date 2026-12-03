using RoadMate.Domain.ValueObjects;
using RoadMate.Domain.Common;

namespace RoadMate.Infrastructure.Notifications;

/// <summary>Mặc định (dev): chỉ ghi log, KHÔNG gửi SMS thật.</summary>
public class LogSmsSender(ILogger<LogSmsSender> logger) : ISmsProvider
{
  public Task<Result<string>> SendAsync(string phoneNumber, string message, CancellationToken cancellationToken = default)
  {
    logger.LogWarning("[SMS-LOG] to {Phone}: {Message}", PhoneNumber.Mask(phoneNumber), message);
    return Task.FromResult(Result.Success("log-" + Guid.NewGuid().ToString("N")[..8]));
  }
}
