using Microsoft.Extensions.Options;
using RoadMate.Application.Abstractions.Chatbot;
using RoadMate.Application.Abstractions.Persistence;
using RoadMate.Application.Chatbot.DTOs.Requests;
using RoadMate.Application.Chatbot.DTOs.Responses;
using RoadMate.Application.Chatbot.Interfaces;
using RoadMate.Application.Chatbot.Mappers;
using RoadMate.Application.Common;
using RoadMate.Domain.Chatbot;
using RoadMate.Domain.Common;

namespace RoadMate.Application.Chatbot.Implements;

public sealed class ChatbotService(
  IChatbotSessionRepository sessionRepository,
  IChatbotMessageRepository messageRepository,
  IChatbotContextBuilder contextBuilder,
  ILlmClient llmClient,
  IUnitOfWork unitOfWork,
  IOptions<LlmOptions> llmOptions,
  TimeProvider timeProvider) : IChatbotService
{
  private const int MaxHistoryChars = 24_000;
  public static readonly Error SessionTripMismatch = Error.Validation("SESSION_TRIP_MISMATCH", "Không thể thay đổi chuyến đi trên phiên trò chuyện đã tồn tại.");

  public async Task<Result<ChatbotReplyResponse>> SendMessageAsync(
    Guid userId,
    Guid sessionId,
    SendChatbotMessageRequest request,
    CancellationToken cancellationToken = default)
  {
    var sessionSnapshot = await sessionRepository.GetOwnedByIdAsync(sessionId, userId, shouldTrackChanges: false, cancellationToken);
    if (sessionSnapshot is null) return ChatbotErrors.SessionNotFound;

    return await CompleteTurnAsync(userId, sessionSnapshot.Id, sessionSnapshot.TripId, isNewSession: false, request.Content, cancellationToken);
  }

  public async Task<Result<ChatbotReplyResponse>> AskAsync(
    Guid userId,
    AskChatbotRequest request,
    CancellationToken cancellationToken = default)
  {
    if (request.SessionId is { } existingSessionId)
    {
      var existingSession = await sessionRepository.GetOwnedByIdAsync(existingSessionId, userId, shouldTrackChanges: false, cancellationToken);
      if (existingSession is null) return ChatbotErrors.SessionNotFound;
      if (request.TripId is { } requestedTripId && existingSession.TripId != requestedTripId)
        return SessionTripMismatch;

      return await CompleteTurnAsync(userId, existingSession.Id, existingSession.TripId, isNewSession: false, request.Content, cancellationToken);
    }

    var newSessionResult = ChatbotSession.Create(userId, null, request.TripId, timeProvider.GetUtcNow());
    if (newSessionResult.IsFailure) return newSessionResult.Error;

    return await CompleteTurnAsync(userId, newSessionResult.Value.Id, newSessionResult.Value.TripId, isNewSession: true, request.Content, cancellationToken, newSessionResult.Value);
  }

  private async Task<Result<ChatbotReplyResponse>> CompleteTurnAsync(
    Guid userId,
    Guid sessionId,
    Guid? tripId,
    bool isNewSession,
    string content,
    CancellationToken cancellationToken,
    ChatbotSession? pendingNewSession = null)
  {
    var userSentAt = timeProvider.GetUtcNow();
    var userMessageResult = ChatbotMessage.CreateUserMessage(sessionId, content, userSentAt);
    if (userMessageResult.IsFailure) return userMessageResult.Error;
    var userMessage = userMessageResult.Value;

    var systemPromptResult = await contextBuilder.BuildSystemPromptAsync(
      userId,
      tripId,
      requireTripAccess: isNewSession,
      cancellationToken);
    if (systemPromptResult.IsFailure) return systemPromptResult.Error;

    var maxHistory = Math.Clamp(llmOptions.Value.MaxHistoryMessages, 0, 50);
    var history = isNewSession || maxHistory == 0
      ? []
      : await messageRepository.ListRecentBySessionAsync(sessionId, maxHistory, cancellationToken);

    var promptMessages = BuildBudgetedPromptMessages(history, userMessage.Content);

    var completionRequest = new LlmCompletionRequest(
      systemPromptResult.Value,
      promptMessages,
      string.IsNullOrWhiteSpace(llmOptions.Value.Model) ? null : llmOptions.Value.Model,
      llmOptions.Value.Temperature,
      llmOptions.Value.MaxOutputTokens);

    var llmResult = await llmClient.CompleteAsync(completionRequest, cancellationToken);
    if (llmResult.IsFailure) return llmResult.Error;

    var rawReplyAt = timeProvider.GetUtcNow();
    var assistantSentAt = rawReplyAt > userSentAt ? rawReplyAt : userSentAt.AddTicks(1);
    var assistantMessageResult = ChatbotMessage.CreateAssistantMessage(
      sessionId,
      llmResult.Value.Content,
      assistantSentAt,
      llmResult.Value.Model,
      llmResult.Value.PromptTokens,
      llmResult.Value.CompletionTokens);
    if (assistantMessageResult.IsFailure) return assistantMessageResult.Error;
    var assistantMessage = assistantMessageResult.Value;

    // Reload and commit inside OptimisticRetry AFTER the LLM HTTP call completes so xmin is never held across 30s I/O.
    return await OptimisticRetry.RunAsync<ChatbotReplyResponse>(unitOfWork, async retryCancellationToken =>
    {
      ChatbotSession trackedSession;
      if (isNewSession)
      {
        trackedSession = pendingNewSession ?? ChatbotSession.Create(userId, null, tripId, userSentAt).Value;
        trackedSession.RecordExchange(userMessage.Content, assistantSentAt);
        await sessionRepository.AddAsync(trackedSession, retryCancellationToken);
      }
      else
      {
        var reloadedSession = await sessionRepository.GetOwnedByIdAsync(sessionId, userId, shouldTrackChanges: true, retryCancellationToken);
        if (reloadedSession is null) return ChatbotErrors.SessionNotFound;
        trackedSession = reloadedSession;
        trackedSession.RecordExchange(userMessage.Content, assistantSentAt);
      }

      await messageRepository.AddRangeAsync([userMessage, assistantMessage], retryCancellationToken);
      await unitOfWork.SaveChangesAsync(retryCancellationToken);

      return new ChatbotReplyResponse(
        trackedSession.ToResponse(),
        userMessage.ToResponse(),
        assistantMessage.ToResponse());
    }, cancellationToken: cancellationToken);
  }

  private static List<LlmChatMessage> BuildBudgetedPromptMessages(IReadOnlyList<ChatbotMessage> history, string currentUserContent)
  {
    var budgetRemaining = Math.Max(0, MaxHistoryChars - currentUserContent.Length);
    var selectedHistory = new List<LlmChatMessage>(history.Count);
    for (var index = history.Count - 1; index >= 0; index--)
    {
      var message = history[index];
      if (message.Content.Length > budgetRemaining) break;
      budgetRemaining -= message.Content.Length;
      selectedHistory.Add(new LlmChatMessage(message.Role, message.Content));
    }
    selectedHistory.Reverse();
    selectedHistory.Add(new LlmChatMessage(ChatbotMessageRole.User, currentUserContent));
    return selectedHistory;
  }
}
