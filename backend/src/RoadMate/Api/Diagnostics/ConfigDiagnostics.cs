namespace RoadMate.Api.Diagnostics;

/// <summary>Ghi cảnh báo lúc khởi động cho những tính năng đang thiếu cấu hình thật (xem docs/SETUP_AND_LIMITATIONS.md).</summary>
public static class ConfigDiagnostics
{
  public static void Report(IConfiguration configuration, ILogger logger, bool isFirebaseCredentialLoaded, bool isDevAuthEnabled)
  {
    if (isDevAuthEnabled) logger.LogWarning("[CONFIG] DevAuth đang bật: mọi request chỉ cần header X-Dev-Uid. Tuyệt đối không dùng ở production.");
    if (!isDevAuthEnabled && (configuration["Firebase:ProjectId"] ?? "").StartsWith("YOUR_"))
      logger.LogWarning("[CONFIG] Firebase:ProjectId vẫn là giá trị mẫu: không xác thực được token thật.");
    var goongApiKey = configuration["Goong:ApiKey"];
    if (string.IsNullOrWhiteSpace(goongApiKey))
      logger.LogWarning("[CONFIG] Thiếu Goong:ApiKey (đặt Goong__ApiKey trong .env hoặc biến môi trường): /routes/*, /places/* và /trips/{{id}}/route sẽ trả lỗi MAP_NOT_CONFIGURED; SMS cảnh báo không kèm địa chỉ chữ.");
    else if (goongApiKey.StartsWith("YOUR_", StringComparison.OrdinalIgnoreCase))
      logger.LogWarning("[CONFIG] Goong:ApiKey vẫn là giá trị mẫu.");
    var smsProvider = (configuration["Sms:Provider"] ?? "log").Trim();
    if (smsProvider.Equals("esms", StringComparison.OrdinalIgnoreCase))
    {
      if (string.IsNullOrWhiteSpace(configuration["Sms:ESms:ApiKey"]) || string.IsNullOrWhiteSpace(configuration["Sms:ESms:SecretKey"]))
        logger.LogWarning("[CONFIG] Sms:Provider=esms nhưng thiếu ApiKey/SecretKey.");
    }
    else if (smsProvider.Equals("textbee", StringComparison.OrdinalIgnoreCase))
    {
      if (string.IsNullOrWhiteSpace(configuration["Sms:TextBee:ApiKey"]))
        logger.LogWarning("[CONFIG] Sms:Provider=textbee nhưng thiếu Sms:TextBee:ApiKey.");
      else if ((configuration["Sms:TextBee:Endpoint"] ?? "").Contains("{deviceId}", StringComparison.OrdinalIgnoreCase) &&
               string.IsNullOrWhiteSpace(configuration["Sms:TextBee:DeviceId"]))
        logger.LogWarning("[CONFIG] Sms:TextBee:Endpoint chứa {{deviceId}} nhưng thiếu Sms:TextBee:DeviceId.");
    }
    else
    {
      logger.LogWarning("[CONFIG] Sms:Provider={Provider}: SMS cảnh báo CHỈ ĐƯỢC GHI LOG, người thân sẽ không nhận được tin nhắn thật.", smsProvider);
    }
    if (!isFirebaseCredentialLoaded)
      logger.LogWarning("[CONFIG] Chưa nạp được service account (Firebase:CredentialPath): push FCM CHỈ ĐƯỢC GHI LOG và upload/đọc media (pre-signed URL) trả 503 STORAGE_NOT_CONFIGURED.");
    else if (string.IsNullOrWhiteSpace(configuration["Storage:Bucket"]))
      logger.LogWarning("[CONFIG] Thiếu Storage:Bucket (vd se405-roadmate.firebasestorage.app): không ký được URL media.");
    if (string.IsNullOrWhiteSpace(configuration["Tracking:AckUrl"]))
      logger.LogWarning("[CONFIG] Tracking:AckUrl để trống: SMS cảnh báo không kèm link để người thân xác nhận 'đã liên lạc được'.");
    if (configuration.GetValue<bool>("Observability:Elasticsearch:Enabled"))
      logger.LogInformation("[CONFIG] Log được đẩy tới Elasticsearch {Uri}.", configuration["Observability:Elasticsearch:Uri"]);
    if ((configuration["Tracking:BaseUrl"] ?? "").Contains("roadmate.app"))
      logger.LogWarning("[CONFIG] Tracking:BaseUrl đang là domain mẫu (roadmate.app): link theo dõi gửi cho người thân chưa mở được.");
    if (configuration.GetValue<bool>("Debug:EnableSimulator")) logger.LogWarning("[CONFIG] Debug:EnableSimulator đang bật.");
    var llmProvider = (configuration["Llm:Provider"] ?? "gemini").Trim();
    if (llmProvider.Equals("mock", StringComparison.OrdinalIgnoreCase))
      logger.LogWarning("[CONFIG] Llm:Provider=mock: chatbot AI đang dùng phản hồi mô phỏng.");
    else if (string.IsNullOrWhiteSpace(configuration["Llm:ApiKey"]) && !configuration.GetValue<bool>("Llm:AllowEmptyApiKey"))
      logger.LogWarning("[CONFIG] Thiếu Llm:ApiKey (đặt Llm__ApiKey trong .env): /chatbot/* sẽ trả lỗi LLM_NOT_CONFIGURED.");
    var cacheProvider = (configuration["Cache:Provider"] ?? "memory").Trim().ToLowerInvariant();
    var cooldownProvider = (configuration["Cache:CooldownProvider"] ?? "auto").Trim().ToLowerInvariant();
    logger.LogInformation("[CONFIG] Cache:Provider={CacheProvider}, Cache:CooldownProvider={CooldownProvider}.", cacheProvider, cooldownProvider);
  }
}
