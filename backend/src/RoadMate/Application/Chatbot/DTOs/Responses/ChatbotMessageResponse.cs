namespace RoadMate.Application.Chatbot.DTOs.Responses;

public sealed record ChatbotMessageResponse(
  Guid Id,
  Guid SessionId,
  string Role,
  string Content,
  DateTimeOffset SentAt,
  string? Model,
  int? PromptTokens,
  int? CompletionTokens);
