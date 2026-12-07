namespace RoadMate.Application.Chatbot.DTOs.Requests;

public sealed record AskChatbotRequest(string Content, Guid? SessionId = null, Guid? TripId = null);
