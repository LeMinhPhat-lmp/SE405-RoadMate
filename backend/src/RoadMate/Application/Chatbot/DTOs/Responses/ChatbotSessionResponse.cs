namespace RoadMate.Application.Chatbot.DTOs.Responses;

public sealed record ChatbotSessionResponse(
  Guid Id,
  string Title,
  Guid? TripId,
  int MessageCount,
  DateTimeOffset LastMessageAt,
  DateTimeOffset CreatedAt);
