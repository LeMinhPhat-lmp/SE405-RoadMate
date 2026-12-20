using RoadMate.Domain.Common;

namespace RoadMate.Infrastructure.Notifications;

/// <summary>Vendor SMS gateway (eSMS, TextBee, log). Internal to Infrastructure: the rest of the system only knows <c>INotificationChannel</c>.</summary>
public interface ISmsProvider
{
  Task<Result<string>> SendAsync(string phoneNumber, string message, CancellationToken cancellationToken = default);
}
