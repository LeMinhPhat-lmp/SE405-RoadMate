using RoadMate.Domain.Common;

namespace RoadMate.Domain.Chatbot;

public static class ChatbotErrors
{
  public static readonly Error SessionNotFound = Error.NotFound("CHATBOT_SESSION_NOT_FOUND", "Không tìm thấy phiên trò chuyện.");
  public static readonly Error InvalidTitle = Error.Validation("INVALID_CHATBOT_TITLE", $"Tiêu đề tối đa {ChatbotSession.MaxTitleLength} ký tự.");
  public static readonly Error MessageRequired = Error.Validation("CHATBOT_MESSAGE_REQUIRED", "Nội dung tin nhắn không được để trống.");
  public static readonly Error MessageTooLong = Error.Validation("CHATBOT_MESSAGE_TOO_LONG", $"Nội dung tin nhắn tối đa {ChatbotMessage.MaxUserContentLength} ký tự.");
  public static readonly Error EmptyLlmResponse = Error.External("LLM_EMPTY_RESPONSE", "Trợ lý AI không trả về nội dung phản hồi.");
}
