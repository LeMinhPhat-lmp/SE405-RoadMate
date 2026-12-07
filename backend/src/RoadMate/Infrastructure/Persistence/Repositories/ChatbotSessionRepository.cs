using Microsoft.EntityFrameworkCore;
using RoadMate.Application.Abstractions.Identity;
using RoadMate.Application.Abstractions.Persistence;
using RoadMate.Application.Common;
using RoadMate.Domain.Chatbot;

namespace RoadMate.Infrastructure.Persistence.Repositories;

public class ChatbotSessionRepository(AppDbContext dbContext, ICurrentUser currentUser, TimeProvider timeProvider)
  : SoftDeleteRepositoryBase<ChatbotSession>(dbContext, currentUser, timeProvider), IChatbotSessionRepository
{
  public Task<ChatbotSession?> GetOwnedByIdAsync(Guid sessionId, Guid userId, bool shouldTrackChanges = false, CancellationToken cancellationToken = default) =>
    Query(shouldTrackChanges).FirstOrDefaultAsync(session => session.Id == sessionId && session.UserId == userId, cancellationToken);

  public async Task<CursorPage<ChatbotSession>> ListByUserPageAsync(
    Guid userId,
    CursorPosition? cursorPosition,
    int limit,
    CancellationToken cancellationToken = default)
  {
    var normalizedLimit = CursorPagination.NormalizeLimit(limit);
    var sessionQuery = Set.AsNoTracking().Where(session => session.UserId == userId);

    if (cursorPosition is not null)
    {
      var cursorSortAt = cursorPosition.SortAt;
      var cursorId = cursorPosition.Id;
      sessionQuery = sessionQuery.Where(session =>
        session.LastMessageAt < cursorSortAt ||
        (session.LastMessageAt == cursorSortAt && session.Id.CompareTo(cursorId) < 0));
    }

    var sessions = await sessionQuery
      .OrderByDescending(session => session.LastMessageAt)
      .ThenByDescending(session => session.Id)
      .Take(normalizedLimit + 1)
      .ToListAsync(cancellationToken);

    return CursorPagination.ToPage(sessions, normalizedLimit, session => new CursorPosition(session.LastMessageAt, session.Id));
  }
}
