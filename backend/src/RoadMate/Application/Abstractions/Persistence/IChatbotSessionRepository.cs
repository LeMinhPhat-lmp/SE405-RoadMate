using RoadMate.Application.Common;
using RoadMate.Domain.Chatbot;

namespace RoadMate.Application.Abstractions.Persistence;

public interface IChatbotSessionRepository : IGenericRepository<ChatbotSession>, ISoftDeleteRepository<ChatbotSession>
{
  Task<ChatbotSession?> GetOwnedByIdAsync(Guid sessionId, Guid userId, bool shouldTrackChanges = false, CancellationToken cancellationToken = default);
  Task<CursorPage<ChatbotSession>> ListByUserPageAsync(Guid userId, CursorPosition? cursorPosition, int limit, CancellationToken cancellationToken = default);
}
