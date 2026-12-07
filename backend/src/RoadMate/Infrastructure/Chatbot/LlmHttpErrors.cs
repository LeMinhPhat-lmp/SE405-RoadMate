using RoadMate.Domain.Common;

namespace RoadMate.Infrastructure.Chatbot;

public static class LlmHttpErrors
{
  public static readonly Error NotConfigured = Error.NotConfigured(
    "LLM_NOT_CONFIGURED",
    "Chưa cấu hình Llm:ApiKey (đặt Llm__ApiKey trong .env hoặc biến môi trường).");

  public static readonly Error KeyRejected = Error.External(
    "LLM_KEY_REJECTED",
    "Nhà cung cấp AI từ chối API key (kiểm tra lại Llm:ApiKey và Llm:Provider).");

  public static readonly Error QuotaExceeded = Error.TooManyRequests(
    "LLM_QUOTA_EXCEEDED",
    "Trợ lý AI đang quá tải hoặc vượt hạn mức, hãy thử lại sau.");

  public static readonly Error BadRequest = Error.External(
    "LLM_BAD_REQUEST",
    "Yêu cầu gửi tới nhà cung cấp AI không hợp lệ (kiểm tra lại Llm:Model hoặc cấu hình).");

  public static readonly Error Unreachable = Error.External(
    "LLM_UNREACHABLE",
    "Không kết nối được tới máy chủ AI.");

  public static readonly Error Timeout = Error.External(
    "LLM_TIMEOUT",
    "Trợ lý AI phản hồi quá chậm (timeout).");

  public static readonly Error InvalidJson = Error.External(
    "LLM_PROVIDER_ERROR",
    "Nhà cung cấp AI trả về dữ liệu không hợp lệ.");

  public static Error FromHttpStatus(int statusCode, string providerName) => statusCode switch
  {
    401 or 403 => KeyRejected,
    429 => QuotaExceeded,
    400 => BadRequest,
    _ => Error.External("LLM_PROVIDER_ERROR", $"{providerName} trả về HTTP {statusCode}.")
  };
}
