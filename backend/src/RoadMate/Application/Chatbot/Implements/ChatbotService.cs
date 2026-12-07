using Microsoft.Extensions.Options;
using RoadMate.Application.Abstractions.Chatbot;
using RoadMate.Application.Abstractions.Persistence;
using RoadMate.Application.Chatbot.DTOs.Requests;
using RoadMate.Application.Chatbot.DTOs.Responses;
using RoadMate.Application.Chatbot.Interfaces;
using RoadMate.Application.Chatbot.Mappers;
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
  public async Task<Result<ChatbotReplyResponse>> SendMessageAsync(
    Guid userId,
    Guid sessionId,
    SendChatbotMessageRequest request,
    CancellationToken cancellationToken = default)
  {
    var session = await sessionRepository.GetOwnedByIdAsync(sessionId, userId, shouldTrackChanges: true, cancellationToken);
    if (session is null) return ChatbotErrors.SessionNotFound;

    return await CompleteTurnAsync(userId, session, isNewSession: false, request.Content, cancellationToken);
  }

  public async Task<Result<ChatbotReplyResponse>> AskAsync(
    Guid userId,
    AskChatbotRequest request,
    CancellationToken cancellationToken = default)
  {
    if (request.SessionId is { } existingSessionId)
    {
      return await SendMessageAsync(userId, existingSessionId, new SendChatbotMessageRequest(request.Content), cancellationToken);
    }

    var sessionResult = ChatbotSession.Create(userId, null, request.TripId, timeProvider.GetUtcNow());
    if (sessionResult.IsFailure) return sessionResult.Error;

    return await CompleteTurnAsync(userId, sessionResult.Value, isNewSession: true, request.Content, cancellationToken);
  }

  private async Task<Result<ChatbotReplyResponse>> CompleteTurnAsync(
    Guid userId,
    ChatbotSession session,
    bool isNewSession,
    string content,
    CancellationToken cancellationToken)
  {
    var userSentAt = timeProvider.GetUtcNow();
    var userMessageResult = ChatbotMessage.CreateUserMessage(session.Id, content, userSentAt);
    if (userMessageResult.IsFailure) return userMessageResult.Error;
    var userMessage = userMessageResult.Value;

    var systemPromptResult = await contextBuilder.BuildSystemPromptAsync(
      userId,
      session.TripId,
      requireTripAccess: isNewSession,
      cancellationToken);
    if (systemPromptResult.IsFailure) return systemPromptResult.Error;

    var maxHistory = Math.Clamp(llmOptions.Value.MaxHistoryMessages, 0, 50);
    var history = isNewSession || maxHistory == 0
      ? []
      : await messageRepository.ListRecentBySessionAsync(session.Id, maxHistory, cancellationToken);

    var promptMessages = new List<LlmChatMessage>(history.Count + 1);
    foreach (var message in history)
      promptMessages.Add(new LlmChatMessage(message.Role, message.Content));
    promptMessages.Add(new LlmChatMessage(ChatbotMessageRole.User, userMessage.Content));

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
      session.Id,
      llmResult.Value.Content,
      assistantSentAt,
      llmResult.Value.Model,
      llmResult.Value.PromptTokens,
      llmResult.Value.CompletionTokens);
    if (assistantMessageResult.IsFailure) return assistantMessageResult.Error;
    var assistantMessage = assistantMessageResult.Value;

    session.RecordExchange(userMessage.Content, assistantSentAt);
    if (isNewSession)
      await sessionRepository.AddAsync(session, cancellationToken);

    await messageRepository.AddRangeAsync([userMessage, assistantMessage], cancellationToken);
    await unitOfWork.SaveChangesAsync(cancellationToken);

    return new ChatbotReplyResponse(
      session.ToResponse(),
      userMessage.ToResponse(),
      assistantMessage.ToResponse());
  }
}
