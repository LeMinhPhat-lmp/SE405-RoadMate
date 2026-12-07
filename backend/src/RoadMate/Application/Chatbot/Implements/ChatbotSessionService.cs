using RoadMate.Application.Abstractions.Persistence;
using RoadMate.Application.Chatbot.DTOs.Requests;
using RoadMate.Application.Chatbot.DTOs.Responses;
using RoadMate.Application.Chatbot.Interfaces;
using RoadMate.Application.Chatbot.Mappers;
using RoadMate.Application.Common;
using RoadMate.Application.Trips.Interfaces;
using RoadMate.Domain.Chatbot;
using RoadMate.Domain.Common;

namespace RoadMate.Application.Chatbot.Implements;

public sealed class ChatbotSessionService(
  IChatbotSessionRepository sessionRepository,
  IChatbotMessageRepository messageRepository,
  ITripRepository tripRepository,
  ITripAccessPolicy tripAccessPolicy,
  IUnitOfWork unitOfWork,
  TimeProvider timeProvider) : IChatbotSessionService
{
  public const int MaxPageLimit = 50;

  public async Task<Result<ChatbotSessionResponse>> CreateSessionAsync(
    Guid userId,
    CreateChatbotSessionRequest? request,
    CancellationToken cancellationToken = default)
  {
    var tripId = request?.TripId;
    if (tripId is { } requestedTripId)
    {
      var trip = await tripRepository.GetByIdAsync(requestedTripId, cancellationToken: cancellationToken);
      if (trip is null || !await tripAccessPolicy.CanViewAsync(userId, trip, cancellationToken))
        return Errors.TripNotFound;
    }

    var sessionResult = ChatbotSession.Create(userId, request?.Title, tripId, timeProvider.GetUtcNow());
    if (sessionResult.IsFailure) return sessionResult.Error;

    await sessionRepository.AddAsync(sessionResult.Value, cancellationToken);
    await unitOfWork.SaveChangesAsync(cancellationToken);
    return sessionResult.Value.ToResponse();
  }

  public async Task<Result<CursorPage<ChatbotSessionResponse>>> ListSessionsAsync(
    Guid userId,
    string? cursor,
    int? limit,
    CancellationToken cancellationToken = default)
  {
    if (!CursorPosition.TryDecode(cursor, out var cursorPosition)) return CursorPagination.InvalidCursor;
    var normalizedLimit = Math.Min(CursorPagination.NormalizeLimit(limit), MaxPageLimit);
    var page = await sessionRepository.ListByUserPageAsync(userId, cursorPosition, normalizedLimit, cancellationToken);
    return new CursorPage<ChatbotSessionResponse>(
      page.Items.Select(session => session.ToResponse()).ToList(),
      page.NextCursor,
      page.HasMore);
  }

  public async Task<Result<ChatbotSessionResponse>> GetSessionAsync(
    Guid userId,
    Guid sessionId,
    CancellationToken cancellationToken = default)
  {
    var session = await sessionRepository.GetOwnedByIdAsync(sessionId, userId, cancellationToken: cancellationToken);
    return session is null ? ChatbotErrors.SessionNotFound : session.ToResponse();
  }

  public async Task<Result> DeleteSessionAsync(
    Guid userId,
    Guid sessionId,
    CancellationToken cancellationToken = default)
  {
    var session = await sessionRepository.GetOwnedByIdAsync(sessionId, userId, shouldTrackChanges: true, cancellationToken);
    if (session is null) return ChatbotErrors.SessionNotFound;

    sessionRepository.Delete(session);
    await unitOfWork.SaveChangesAsync(cancellationToken);
    return Result.Success();
  }

  public async Task<Result<CursorPage<ChatbotMessageResponse>>> ListMessagesAsync(
    Guid userId,
    Guid sessionId,
    string? cursor,
    int? limit,
    CancellationToken cancellationToken = default)
  {
    if (!CursorPosition.TryDecode(cursor, out var cursorPosition)) return CursorPagination.InvalidCursor;

    var session = await sessionRepository.GetOwnedByIdAsync(sessionId, userId, cancellationToken: cancellationToken);
    if (session is null) return ChatbotErrors.SessionNotFound;

    var normalizedLimit = Math.Min(CursorPagination.NormalizeLimit(limit), MaxPageLimit);
    var page = await messageRepository.ListBySessionPageAsync(sessionId, cursorPosition, normalizedLimit, cancellationToken);
    return new CursorPage<ChatbotMessageResponse>(
      page.Items.Select(message => message.ToResponse()).ToList(),
      page.NextCursor,
      page.HasMore);
  }
}
