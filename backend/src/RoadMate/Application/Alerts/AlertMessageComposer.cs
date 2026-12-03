using System.Globalization;
using System.Text;
using RoadMate.Application.Common;
using RoadMate.Domain.Alerts;
using RoadMate.Domain.Common;

namespace RoadMate.Application.Alerts;

/// <summary>Pure composition of SMS/push text (Vietnamese, legacy wording). No I/O, no clock: <c>now</c> is passed in.</summary>
public static class AlertMessageComposer
{
  /// <param name="address">Reverse-geocoded address; null when unavailable.</param>
  /// <param name="ackUrl">The contact's private acknowledgement link; null when Tracking:AckUrl is not configured.</param>
  public static NotificationContent ForAlert(Alert alert, IAlertTypePolicy alertTypePolicy, OwnerInfo ownerInfo, bool isRepeat, DateTimeOffset timestamp, string? address = null, string? ackUrl = null)
  {
    var messageBuilder = new StringBuilder("[RoadMate]");
    if (isRepeat) messageBuilder.Append(" CẬP NHẬT");
    messageBuilder.Append(CultureInfo.InvariantCulture, $" {ownerInfo.Name} {alertTypePolicy.ReasonText}. Vị trí: https://maps.google.com/?q={alert.Lat.ToCoordinate()},{alert.Lng.ToCoordinate()}");
    if (!string.IsNullOrWhiteSpace(address)) messageBuilder.Append($" (gần {address})");
    messageBuilder.Append(CultureInfo.InvariantCulture, $". Lúc {timestamp.ToOffset(TimeSpan.FromHours(7)):HH:mm dd/MM}.");
    if (!string.IsNullOrWhiteSpace(ownerInfo.BloodType)) messageBuilder.Append($" Nhóm máu: {ownerInfo.BloodType}.");
    if (!string.IsNullOrWhiteSpace(ownerInfo.PlateNumber)) messageBuilder.Append($" Biển số: {ownerInfo.PlateNumber}.");
    if (alert.Battery is not null) messageBuilder.Append(CultureInfo.InvariantCulture, $" Pin: {alert.Battery}%.");
    messageBuilder.Append(" Hãy liên lạc ngay hoặc gọi 113/115.");
    if (!string.IsNullOrWhiteSpace(ackUrl)) messageBuilder.Append($" Đã liên lạc được? Xác nhận: {ackUrl}");
    return new NotificationContent(messageBuilder.ToString(), isRepeat ? "RoadMate: CẬP NHẬT cảnh báo" : "RoadMate: CẢNH BÁO KHẨN CẤP",
      new Dictionary<string, string>
      {
        ["type"] = "alert",
        ["alertId"] = alert.Id.ToString(),
        ["tripId"] = alert.TripId.ToString(),
        ["alertType"] = EnumWire.ToWire(alert.Type),
        ["ownerName"] = ownerInfo.Name,
        ["lat"] = alert.Lat.ToCoordinate(),
        ["lng"] = alert.Lng.ToCoordinate()
      });
  }

  /// <summary>"Is safe" notice, or (lostSignal) "signal is back".</summary>
  public static NotificationContent Closed(Alert alert, string ownerName) => alert.Type == AlertType.LostSignal
    ? new($"[RoadMate] {ownerName} đã có tín hiệu trở lại. Vui lòng bỏ qua các cảnh báo mất tín hiệu trước.", "RoadMate: đã có tín hiệu",
        new Dictionary<string, string> { ["type"] = "signal_restored", ["alertId"] = alert.Id.ToString() })
    : new($"[RoadMate] {ownerName} đã xác nhận AN TOÀN. Vui lòng bỏ qua các cảnh báo trước.", "RoadMate: đã an toàn",
        new Dictionary<string, string> { ["type"] = "safe", ["alertId"] = alert.Id.ToString() });
}
