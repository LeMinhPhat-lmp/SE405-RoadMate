using RoadMate.Application.Abstractions.Messaging;
using RoadMate.Application.Abstractions.Persistence;
using RoadMate.Application.Alerts.DTOs.Responses;
using RoadMate.Application.Contacts.Interfaces;
using RoadMate.Domain.Alerts;
using RoadMate.Domain.Common;

namespace RoadMate.Application.Contacts.Implements;

/// <summary>Immediate test SMS (+push when linked) in Live mode. Not stored in the outbox: the caller wants the result now.</summary>
public class ContactTestService(IUserRepository userRepository, IEmergencyContactRepository emergencyContactRepository, IEnumerable<INotificationChannel> notificationChannels, ICooldown cooldown) : IContactTestService
{
  private static readonly TimeSpan UserCooldown = TimeSpan.FromSeconds(30);
  private static readonly TimeSpan PhoneCooldown = TimeSpan.FromMinutes(2);

  public async Task<Result<List<DeliveryResponse>>> TestAsync(Guid userId, Guid contactId, CancellationToken cancellationToken)
  {
    var emergencyContact = await emergencyContactRepository.GetOwnedAsync(userId, contactId, cancellationToken);
    if (emergencyContact is null) return Errors.ContactNotFound;
    var user = await userRepository.GetByIdAsync(userId, cancellationToken: cancellationToken);
    if (user is null) return Errors.UserNotSynced;

    if (!await cooldown.TryAcquireAsync($"contact-test:u:{userId}", UserCooldown, cancellationToken))
      return Error.TooManyRequests("CONTACT_TEST_COOLDOWN", "Vui lòng đợi trước khi gửi lại tin nhắn thử.");
    if (!await cooldown.TryAcquireAsync($"contact-test:p:{emergencyContact.Phone}", PhoneCooldown, cancellationToken))
      return Error.TooManyRequests("CONTACT_TEST_PHONE_COOLDOWN", "Số điện thoại này vừa nhận tin nhắn thử, vui lòng thử lại sau.");

    var messageBody = $"[RoadMate] Tin nhắn thử: {user.Name} đã thêm bạn làm người liên hệ khẩn cấp.";
    var payloadData = new Dictionary<string, string> { ["type"] = "test" };
    var deliveryResponses = new List<DeliveryResponse>();

    var smsChannel = notificationChannels.FirstOrDefault(channel => channel.Channel == DeliveryChannel.Sms);
    if (smsChannel is not null) deliveryResponses.Add(await SendAsync(smsChannel, emergencyContact.Id, emergencyContact.Phone, messageBody, payloadData, cancellationToken));

    var pushChannel = notificationChannels.FirstOrDefault(channel => channel.Channel == DeliveryChannel.Push);
    if (pushChannel is not null && emergencyContact.LinkedUserId is { } linkedUserId)
    {
      var fcmTokensByUserId = await userRepository.GetFcmTokensAsync([linkedUserId], cancellationToken);
      if (fcmTokensByUserId.TryGetValue(linkedUserId, out var fcmToken)) deliveryResponses.Add(await SendAsync(pushChannel, emergencyContact.Id, fcmToken, messageBody, payloadData, cancellationToken));
    }
    return deliveryResponses;
  }

  private static async Task<DeliveryResponse> SendAsync(INotificationChannel notificationChannel, Guid contactId, string recipient, string messageBody, IReadOnlyDictionary<string, string> payloadData, CancellationToken cancellationToken)
  {
    var sendResult = await notificationChannel.SendAsync(new NotificationMessage(recipient, "RoadMate: tin nhắn thử", messageBody, payloadData), cancellationToken);
    return new DeliveryResponse(contactId, EnumWire.ToWire(notificationChannel.Channel), sendResult.IsSuccess ? "sent" : "failed", sendResult.IsFailure ? sendResult.Error.Message : null);
  }
}
