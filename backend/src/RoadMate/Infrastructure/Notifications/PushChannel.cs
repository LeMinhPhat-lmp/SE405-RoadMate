using RoadMate.Application.Abstractions.Messaging;
using RoadMate.Domain.Alerts;
using RoadMate.Domain.Common;

namespace RoadMate.Infrastructure.Notifications;

public sealed class PushChannel(IPushProvider pushProvider) : INotificationChannel
{
  public DeliveryChannel Channel => DeliveryChannel.Push;

  public Task<Result<string>> SendAsync(NotificationMessage notificationMessage, CancellationToken cancellationToken) =>
    pushProvider.SendAsync(notificationMessage.Recipient, notificationMessage.Title, notificationMessage.Body, new Dictionary<string, string>(notificationMessage.Data), cancellationToken);
}
