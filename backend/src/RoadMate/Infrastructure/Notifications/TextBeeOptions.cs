namespace RoadMate.Infrastructure.Notifications;

public class TextBeeOptions
{
  public string ApiKey { get; set; } = "";
  /// <summary>ID thiết bị Android trên TextBee (tùy chọn khi dùng endpoint toàn cục; bắt buộc nếu Endpoint có <c>{deviceId}</c>).</summary>
  public string DeviceId { get; set; } = "";
  /// <summary>Khe SIM tùy chọn cho điện thoại 2 SIM (0 = SIM 1, 1 = SIM 2).</summary>
  public int? SimSlotIndex { get; set; }
  /// <summary>
  /// URL gửi SMS của TextBee. Hỗ trợ placeholder <c>{deviceId}</c> nếu dùng route theo thiết bị
  /// (vd <c>https://api.textbee.dev/api/v1/gateway/devices/{deviceId}/send-sms</c>).
  /// </summary>
  public string Endpoint { get; set; } = "https://api.textbee.dev/api/v1/gateway/send-sms";
  public int TimeoutSeconds { get; set; } = 15;
}
