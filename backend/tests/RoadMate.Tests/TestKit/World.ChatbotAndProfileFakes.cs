using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using RoadMate.Application.Abstractions.Chatbot;
using RoadMate.Application.Abstractions.Persistence;
using RoadMate.Application.Accounts.DTOs.Responses;
using RoadMate.Application.Chatbot;
using RoadMate.Application.Common;
using RoadMate.Domain.Abstractions;
using RoadMate.Domain.Chatbot;
using RoadMate.Domain.Common;
using RoadMate.Domain.Trips;

namespace RoadMate.Tests.TestKit;

public sealed partial class World
{
  public readonly List<ChatbotSession> ChatbotSessions = [];
  public readonly List<ChatbotMessage> ChatbotMessages = [];
  public readonly FakeLlm Llm = new();

  private void RegisterProfileAndChatbotFakes(IServiceCollection services)
  {
    services.AddSingleton(Options.Create(new LlmOptions { Provider = "gemini", ApiKey = "test-key", Model = "gemini-2.5-flash", MaxHistoryMessages = 20 }));
    services.AddScoped<IUserProfileReadModel>(_ => new FakeUserProfileRead(this));
    services.AddScoped<IChatbotSessionRepository>(_ => new FakeChatbotSessions(this));
    services.AddScoped<IChatbotMessageRepository>(_ => new FakeChatbotMessages(this));
    services.AddSingleton<ILlmClient>(Llm);
  }

  public sealed class FakeLlm : ILlmClient
  {
    public List<LlmCompletionRequest> Requests { get; } = [];
    public Func<LlmCompletionRequest, Result<LlmCompletionResponse>>? Handler { get; set; }
    public string NextReply { get; set; } = "Hãy kiểm tra phanh, lốp và mang theo áo mưa trước khi khởi hành.";
    public string NextModel { get; set; } = "gemini-2.5-flash";

    public Task<Result<LlmCompletionResponse>> CompleteAsync(LlmCompletionRequest request, CancellationToken cancellationToken = default)
    {
      Requests.Add(request);
      if (Handler is not null) return Task.FromResult(Handler(request));
      return Task.FromResult(Result<LlmCompletionResponse>.Success(
        new LlmCompletionResponse(NextReply, NextModel, 120, 45)));
    }
  }

  private sealed class FakeUserProfileRead(World w) : IUserProfileReadModel
  {
    public Task<bool> ExistsAsync(Guid userId, CancellationToken cancellationToken = default) =>
      Task.FromResult(w.Users.Any(user => !user.IsDeleted && user.Id == userId));

    public Task<UserProfileResponse?> GetPublicProfileAsync(Guid viewerUserId, Guid targetUserId, CancellationToken cancellationToken = default)
    {
      var user = w.Users.FirstOrDefault(candidate => !candidate.IsDeleted && candidate.Id == targetUserId);
      if (user is null) return Task.FromResult<UserProfileResponse?>(null);

      var publicTrips = w.Trips.Where(trip =>
        !trip.IsDeleted &&
        trip.OwnerId == targetUserId &&
        trip.Visibility == TripVisibility.Public &&
        trip.Status == TripStatus.Finished &&
        trip.PublishedAt != null).ToList();

      var stats = new UserProfileStatsDto(
        publicTrips.Count,
        Math.Round(publicTrips.Sum(trip => trip.DistanceKm), 2),
        publicTrips.Sum(trip => trip.LikeCount),
        publicTrips.Sum(trip => trip.CloneCount));

      return Task.FromResult<UserProfileResponse?>(new UserProfileResponse(
        user.Id,
        user.Name,
        user.AvatarUrl,
        user.VehicleType,
        user.CreatedAt,
        stats,
        viewerUserId == targetUserId));
    }
  }

  private sealed class FakeChatbotSessions(World w) : IChatbotSessionRepository
  {
    private IEnumerable<ChatbotSession> Active => w.ChatbotSessions.Where(session => !session.IsDeleted);

    public Task<ChatbotSession?> GetByIdAsync(Guid id, bool trackChanges = false, CancellationToken ct = default) =>
      Task.FromResult(Active.FirstOrDefault(session => session.Id == id));

    public Task<List<ChatbotSession>> ListEntitiesAsync(int? skip, int? take, bool trackChanges = false, CancellationToken ct = default) =>
      Task.FromResult(Slice(Active, skip, take));

    public Task AddAsync(ChatbotSession entity, CancellationToken ct = default)
    {
      if (entity.CreatedAt == default)
        typeof(AuditableEntity).GetProperty(nameof(AuditableEntity.CreatedAt))!.SetValue(entity, w.Clock.Now);
      w.ChatbotSessions.Add(entity);
      return Task.CompletedTask;
    }

    public Task AddRangeAsync(IEnumerable<ChatbotSession> entities, CancellationToken ct = default)
    {
      foreach (var entity in entities) AddAsync(entity, ct);
      return Task.CompletedTask;
    }

    public void Update(ChatbotSession entity) { }
    public void Remove(ChatbotSession entity) => w.ChatbotSessions.Remove(entity);
    public void RemoveRange(IEnumerable<ChatbotSession> entities) { foreach (var entity in entities.ToList()) w.ChatbotSessions.Remove(entity); }
    public void Delete(ChatbotSession entity) { entity.SoftDelete(Guid.Empty, w.Clock.Now); entity.Touch(w.Clock.Now); }
    public void DeleteRange(IEnumerable<ChatbotSession> entities) { foreach (var entity in entities) Delete(entity); }

    public Task<ChatbotSession?> GetOwnedByIdAsync(Guid sessionId, Guid userId, bool shouldTrackChanges = false, CancellationToken ct = default) =>
      Task.FromResult(Active.FirstOrDefault(session => session.Id == sessionId && session.UserId == userId));

    public Task<CursorPage<ChatbotSession>> ListByUserPageAsync(Guid userId, CursorPosition? cursorPosition, int limit, CancellationToken ct = default)
    {
      var normalizedLimit = CursorPagination.NormalizeLimit(limit);
      var query = Active.Where(session => session.UserId == userId);
      if (cursorPosition is not null)
      {
        query = query.Where(session =>
          session.LastMessageAt < cursorPosition.SortAt ||
          (session.LastMessageAt == cursorPosition.SortAt && session.Id.CompareTo(cursorPosition.Id) < 0));
      }

      var rows = query
        .OrderByDescending(session => session.LastMessageAt)
        .ThenByDescending(session => session.Id)
        .Take(normalizedLimit + 1)
        .ToList();

      return Task.FromResult(CursorPagination.ToPage(rows, normalizedLimit, session => new CursorPosition(session.LastMessageAt, session.Id)));
    }
  }

  private sealed class FakeChatbotMessages(World w) : IChatbotMessageRepository
  {
    public Task<ChatbotMessage?> GetByIdAsync(Guid id, bool trackChanges = false, CancellationToken ct = default) =>
      Task.FromResult(w.ChatbotMessages.FirstOrDefault(message => message.Id == id));

    public Task<List<ChatbotMessage>> ListEntitiesAsync(int? skip, int? take, bool trackChanges = false, CancellationToken ct = default) =>
      Task.FromResult(Slice(w.ChatbotMessages, skip, take));

    public Task AddAsync(ChatbotMessage entity, CancellationToken ct = default)
    {
      if (entity.CreatedAt == default)
        typeof(AuditableEntity).GetProperty(nameof(AuditableEntity.CreatedAt))!.SetValue(entity, w.Clock.Now);
      w.ChatbotMessages.Add(entity);
      return Task.CompletedTask;
    }

    public Task AddRangeAsync(IEnumerable<ChatbotMessage> entities, CancellationToken ct = default)
    {
      foreach (var entity in entities) AddAsync(entity, ct);
      return Task.CompletedTask;
    }

    public void Update(ChatbotMessage entity) { }
    public void Remove(ChatbotMessage entity) => w.ChatbotMessages.Remove(entity);
    public void RemoveRange(IEnumerable<ChatbotMessage> entities) { foreach (var entity in entities.ToList()) w.ChatbotMessages.Remove(entity); }

    public Task<CursorPage<ChatbotMessage>> ListBySessionPageAsync(Guid sessionId, CursorPosition? cursorPosition, int limit, CancellationToken ct = default)
    {
      var normalizedLimit = CursorPagination.NormalizeLimit(limit);
      var query = w.ChatbotMessages.Where(message => message.SessionId == sessionId);
      if (cursorPosition is not null)
      {
        query = query.Where(message =>
          message.SentAt > cursorPosition.SortAt ||
          (message.SentAt == cursorPosition.SortAt && message.Id.CompareTo(cursorPosition.Id) > 0));
      }

      var rows = query
        .OrderBy(message => message.SentAt)
        .ThenBy(message => message.Id)
        .Take(normalizedLimit + 1)
        .ToList();

      return Task.FromResult(CursorPagination.ToPage(rows, normalizedLimit, message => new CursorPosition(message.SentAt, message.Id)));
    }

    public Task<IReadOnlyList<ChatbotMessage>> ListRecentBySessionAsync(Guid sessionId, int take, CancellationToken ct = default)
    {
      if (take <= 0) return Task.FromResult<IReadOnlyList<ChatbotMessage>>([]);
      var rows = w.ChatbotMessages
        .Where(message => message.SessionId == sessionId)
        .OrderByDescending(message => message.SentAt)
        .ThenByDescending(message => message.Id)
        .Take(take)
        .ToList();
      rows.Reverse();
      return Task.FromResult<IReadOnlyList<ChatbotMessage>>(rows);
    }
  }
}
