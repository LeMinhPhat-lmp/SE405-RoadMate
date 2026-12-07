using Microsoft.EntityFrameworkCore;
using RoadMate.Application.Abstractions.Persistence;
using RoadMate.Application.Common;
using RoadMate.Domain.Chatbot;

namespace RoadMate.Infrastructure.Persistence.Repositories;

public class ChatbotMessageRepository(AppDbContext dbContext)
  : RepositoryBase<ChatbotMessage>(dbContext), IChatbotMessageRepository
{
  public async Task<CursorPage<ChatbotMessage>> ListBySessionPageAsync(
    Guid sessionId,
    CursorPosition? cursorPosition,
    int limit,
    CancellationToken cancellationToken = default)
  {
    var normalizedLimit = CursorPagination.NormalizeLimit(limit);
    var messageQuery = Set.AsNoTracking().Where(message => message.SessionId == sessionId);

    if (cursorPosition is not null)
    {
      var cursorSortAt = cursorPosition.SortAt;
      var cursorId = cursorPosition.Id;
      messageQuery = messageQuery.Where(message =>
        message.SentAt > cursorSortAt ||
        (message.SentAt == cursorSortAt && message.Id.CompareTo(cursorId) > 0));
    }

    var messages = await messageQuery
      .OrderBy(message => message.SentAt)
      .ThenBy(message => message.Id)
      .Take(normalizedLimit + 1)
      .ToListAsync(cancellationToken);

    return CursorPagination.ToPage(messages, normalizedLimit, message => new CursorPosition(message.SentAt, message.Id));
  }

  public async Task<IReadOnlyList<ChatbotMessage>> ListRecentBySessionAsync(
    Guid sessionId,
    int take,
    CancellationToken cancellationToken = default)
  {
    if (take <= 0) return [];

    var recentMessages = await Set.AsNoTracking()
      .Where(message => message.SessionId == sessionId)
      .OrderByDescending(message => message.SentAt)
      .ThenByDescending(message => message.Id)
      .Take(take)
      .ToListAsync(cancellationToken);

    recentMessages.Reverse();
    return recentMessages;
  }
}
