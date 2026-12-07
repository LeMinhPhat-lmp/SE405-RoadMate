using RoadMate.Application.Chatbot.DTOs.Responses;
using RoadMate.Domain.Chatbot;
using RoadMate.Domain.Common;

namespace RoadMate.Application.Chatbot.Mappers;

public static class ChatbotMappers
{
  public static ChatbotSessionResponse ToResponse(this ChatbotSession session) =>
    new(
      session.Id,
      session.Title,
      session.TripId,
      session.MessageCount,
      session.LastMessageAt,
      session.CreatedAt);

  public static ChatbotMessageResponse ToResponse(this ChatbotMessage message) =>
    new(
      message.Id,
      message.SessionId,
      EnumWire.ToWire(message.Role),
      message.Content,
      message.SentAt,
      message.Model,
      message.PromptTokens,
      message.CompletionTokens);
}
