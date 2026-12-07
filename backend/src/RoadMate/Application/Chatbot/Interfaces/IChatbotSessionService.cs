using RoadMate.Application.Chatbot.DTOs.Requests;
using RoadMate.Application.Chatbot.DTOs.Responses;
using RoadMate.Application.Common;
using RoadMate.Domain.Common;

namespace RoadMate.Application.Chatbot.Interfaces;

public interface IChatbotSessionService
{
  Task<Result<ChatbotSessionResponse>> CreateSessionAsync(Guid userId, CreateChatbotSessionRequest? request, CancellationToken cancellationToken = default);
  Task<Result<CursorPage<ChatbotSessionResponse>>> ListSessionsAsync(Guid userId, string? cursor, int? limit, CancellationToken cancellationToken = default);
  Task<Result<ChatbotSessionResponse>> GetSessionAsync(Guid userId, Guid sessionId, CancellationToken cancellationToken = default);
  Task<Result> DeleteSessionAsync(Guid userId, Guid sessionId, CancellationToken cancellationToken = default);
  Task<Result<CursorPage<ChatbotMessageResponse>>> ListMessagesAsync(Guid userId, Guid sessionId, string? cursor, int? limit, CancellationToken cancellationToken = default);
}
