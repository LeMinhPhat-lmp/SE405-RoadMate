using RoadMate.Domain.Common;

namespace RoadMate.Infrastructure.Notifications;

public interface IPushProvider
{
  Task<Result<string>> SendAsync(string fcmToken, string title, string body, IDictionary<string, string>? payloadData = null, CancellationToken cancellationToken = default);
}
