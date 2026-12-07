namespace RoadMate.Application.Chatbot.DTOs.Requests;

public sealed record CreateChatbotSessionRequest(string? Title, Guid? TripId);
