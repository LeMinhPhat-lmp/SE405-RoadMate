namespace RoadMate.Application.Chatbot.DTOs.Responses;

public sealed record ChatbotReplyResponse(
  ChatbotSessionResponse Session,
  ChatbotMessageResponse UserMessage,
  ChatbotMessageResponse AssistantMessage);
