using Microsoft.Extensions.Options;
using RoadMate.Application.Abstractions.Messaging;
using RoadMate.Application.Abstractions.Persistence;
using RoadMate.Application.Alerts.Interfaces;
using RoadMate.Application.Common;
using RoadMate.Application.Maps;
using RoadMate.Application.Maps.Interfaces;
using RoadMate.Application.Tracking;
using RoadMate.Domain.Alerts;

namespace RoadMate.Application.Alerts.Implements;

public class DeliveryMessageBuilder(IAlertPolicyResolver alertPolicyResolver, IGeocodingService geocodingService, IOptions<TrackingOptions> trackingOptions, TimeProvider timeProvider) : IDeliveryMessageBuilder
{
  /// <summary>The address is a convenience: past this time the SMS goes without it instead of delaying the alert.</summary>
  private static readonly TimeSpan AddressTimeout = TimeSpan.FromSeconds(3);

  public async Task<NotificationMessage?> BuildAsync(NotificationDelivery delivery, DeliveryContext deliveryContext, CancellationToken cancellationToken)
  {
    var recipientAddress = delivery.Channel == DeliveryChannel.Push ? deliveryContext.PushToken : deliveryContext.Phone;
    if (string.IsNullOrEmpty(recipientAddress)) return null;

    NotificationContent notificationContent;
    if (delivery.Kind == NotificationKind.Closed) notificationContent = AlertMessageComposer.Closed(deliveryContext.Alert, deliveryContext.Owner.Name);
    else
    {
      var formattedAddress = await TryGetAddressAsync(deliveryContext.Alert.Lat, deliveryContext.Alert.Lng, cancellationToken);
      var acknowledgmentUrl = deliveryContext.AckToken is null ? null : TrackingUrl.Build(trackingOptions.Value.AckUrl, deliveryContext.AckToken);
      notificationContent = AlertMessageComposer.ForAlert(deliveryContext.Alert, alertPolicyResolver.For(deliveryContext.Alert.Type), new OwnerInfo(deliveryContext.Owner.Name, deliveryContext.Owner.BloodType, deliveryContext.Owner.PlateNumber),
        delivery.Kind == NotificationKind.Repeat, timeProvider.GetUtcNow(), formattedAddress, acknowledgmentUrl);
    }
    return new NotificationMessage(recipientAddress, notificationContent.PushTitle, notificationContent.Sms, notificationContent.Data);
  }

  /// <summary>Any failure (no key, quota, timeout) returns null: the alert must still go out.</summary>
  private async Task<string?> TryGetAddressAsync(double latitude, double longitude, CancellationToken cancellationToken)
  {
    using var timeoutTokenSource = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
    timeoutTokenSource.CancelAfter(AddressTimeout);
    try
    {
      var reverseGeocodeResult = await geocodingService.ReverseAsync(latitude, longitude, timeoutTokenSource.Token);
      return reverseGeocodeResult.IsSuccess && !string.IsNullOrWhiteSpace(reverseGeocodeResult.Value.Address) ? reverseGeocodeResult.Value.Address : null;
    }
    catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested) { return null; }
  }
}
