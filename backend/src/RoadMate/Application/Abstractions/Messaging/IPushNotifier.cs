using RoadMate.Domain.Abstractions;
using RoadMate.Domain.Alerts;
using RoadMate.Domain.Common;

namespace RoadMate.Application.Abstractions.Messaging;

/// <summary>Best-effort push to app users (monitors, groups). Failures are swallowed and counted.</summary>
public interface IPushNotifier
{
  Task<int> NotifyUsersAsync(IReadOnlyCollection<Guid> userIds, PushContent pushContent, CancellationToken cancellationToken = default);
  Task<Result<string>> NotifyTokenAsync(string fcmToken, PushContent pushContent, CancellationToken cancellationToken = default);
}
