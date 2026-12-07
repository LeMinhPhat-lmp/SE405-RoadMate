using RoadMate.Domain.Abstractions;
using RoadMate.Domain.Common;

namespace RoadMate.Domain.Chatbot;

public sealed class ChatbotSession : FullAuditedEntity, IAggregateRoot
{
  public const int MaxTitleLength = 120;
  public const int AutoTitleMaxLength = 80;
  public const string DefaultTitle = "Cuộc trò chuyện mới";

  private ChatbotSession() { }

  public Guid UserId { get; private set; }
  public Guid? TripId { get; private set; }
  public string Title { get; private set; } = DefaultTitle;
  public DateTimeOffset LastMessageAt { get; private set; }
  public int MessageCount { get; private set; }

  public static Result<ChatbotSession> Create(Guid userId, string? title, Guid? tripId, DateTimeOffset now)
  {
    var normalizedTitle = string.IsNullOrWhiteSpace(title) ? DefaultTitle : title.Trim();
    if (normalizedTitle.Length > MaxTitleLength) return ChatbotErrors.InvalidTitle;

    return new ChatbotSession
    {
      Id = Guid.NewGuid(),
      UserId = userId,
      TripId = tripId,
      Title = normalizedTitle,
      LastMessageAt = now,
      MessageCount = 0
    };
  }

  public void RecordExchange(string userMessageContent, DateTimeOffset now)
  {
    if (MessageCount == 0 && Title == DefaultTitle && !string.IsNullOrWhiteSpace(userMessageContent))
    {
      Title = BuildAutoTitle(userMessageContent);
    }

    MessageCount += 2;
    LastMessageAt = now;
    Touch(now);
  }

  private static string BuildAutoTitle(string content)
  {
    var singleLine = string.Join(' ', content.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
    if (singleLine.Length <= AutoTitleMaxLength) return singleLine;
    return singleLine[..(AutoTitleMaxLength - 3)].TrimEnd() + "...";
  }
}
