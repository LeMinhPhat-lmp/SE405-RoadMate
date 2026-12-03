using Microsoft.Extensions.Options;
using RoadMate.Application.Abstractions.Messaging;
using RoadMate.Application.Common;
using RoadMate.Domain.Alerts;
using RoadMate.Domain.Common;

namespace RoadMate.Infrastructure.Notifications;

public sealed class SmsChannel(ISmsProvider smsProvider, IOptions<SmsOptions> smsOptions) : INotificationChannel
{
  public DeliveryChannel Channel => DeliveryChannel.Sms;

  public Task<Result<string>> SendAsync(NotificationMessage notificationMessage, CancellationToken cancellationToken) =>
    smsProvider.SendAsync(notificationMessage.Recipient, smsOptions.Value.StripDiacritics ? TextHelper.StripDiacritics(notificationMessage.Body) : notificationMessage.Body, cancellationToken);
}
