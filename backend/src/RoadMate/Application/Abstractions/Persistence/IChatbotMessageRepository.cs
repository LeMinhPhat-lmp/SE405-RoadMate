using RoadMate.Application.Common;
using RoadMate.Domain.Chatbot;

namespace RoadMate.Application.Abstractions.Persistence;

public interface IChatbotMessageRepository : IGenericRepository<ChatbotMessage>
{
  Task<CursorPage<ChatbotMessage>> ListBySessionPageAsync(Guid sessionId, CursorPosition? cursorPosition, int limit, CancellationToken cancellationToken = default);
  Task<IReadOnlyList<ChatbotMessage>> ListRecentBySessionAsync(Guid sessionId, int take, CancellationToken cancellationToken = default);
}
