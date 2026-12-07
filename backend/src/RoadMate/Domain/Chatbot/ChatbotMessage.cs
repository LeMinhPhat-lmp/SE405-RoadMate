using RoadMate.Domain.Abstractions;
using RoadMate.Domain.Common;

namespace RoadMate.Domain.Chatbot;

public sealed class ChatbotMessage : AuditableEntity
{
  public const int MaxUserContentLength = 4000;
  public const int MaxStoredContentLength = 16000;
  public const int MaxModelNameLength = 100;

  private ChatbotMessage() { }

  public Guid SessionId { get; private set; }
  public ChatbotMessageRole Role { get; private set; }
  public string Content { get; private set; } = string.Empty;
  public DateTimeOffset SentAt { get; private set; }
  public string? Model { get; private set; }
  public int? PromptTokens { get; private set; }
  public int? CompletionTokens { get; private set; }

  public static Result<ChatbotMessage> CreateUserMessage(Guid sessionId, string? content, DateTimeOffset sentAt)
  {
    var trimmed = string.IsNullOrWhiteSpace(content) ? null : content.Trim();
    if (trimmed is null) return ChatbotErrors.MessageRequired;
    if (trimmed.Length > MaxUserContentLength) return ChatbotErrors.MessageTooLong;

    return new ChatbotMessage
    {
      Id = Guid.NewGuid(),
      SessionId = sessionId,
      Role = ChatbotMessageRole.User,
      Content = trimmed,
      SentAt = sentAt
    };
  }

  public static Result<ChatbotMessage> CreateAssistantMessage(
    Guid sessionId,
    string? content,
    DateTimeOffset sentAt,
    string? model,
    int? promptTokens,
    int? completionTokens)
  {
    var trimmed = string.IsNullOrWhiteSpace(content) ? null : content.Trim();
    if (trimmed is null) return ChatbotErrors.EmptyLlmResponse;
    if (trimmed.Length > MaxStoredContentLength) trimmed = trimmed[..MaxStoredContentLength];

    var normalizedModel = string.IsNullOrWhiteSpace(model) ? null : model.Trim();
    if (normalizedModel is { Length: > MaxModelNameLength }) normalizedModel = normalizedModel[..MaxModelNameLength];

    return new ChatbotMessage
    {
      Id = Guid.NewGuid(),
      SessionId = sessionId,
      Role = ChatbotMessageRole.Assistant,
      Content = trimmed,
      SentAt = sentAt,
      Model = normalizedModel,
      PromptTokens = promptTokens is >= 0 ? promptTokens : null,
      CompletionTokens = completionTokens is >= 0 ? completionTokens : null
    };
  }
}
