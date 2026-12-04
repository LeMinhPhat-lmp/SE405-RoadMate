using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using RoadMate.Application.Abstractions.Messaging;
using RoadMate.Application.Abstractions.Persistence;
using RoadMate.Application.Common;
using RoadMate.Application.Groups.DTOs.Responses;
using RoadMate.Application.Groups.Mappers;
using RoadMate.Domain.Abstractions;
using RoadMate.Domain.Groups;

namespace RoadMate.Tests.TestKit;

public sealed partial class World
{
  private GroupMessage HydrateMessage(GroupMessage groupMessage)
  {
    var now = Clock.Now;
    if (groupMessage.CreatedAt == default)
    {
      typeof(AuditableEntity).GetProperty(nameof(AuditableEntity.CreatedAt))!.SetValue(groupMessage, now);
    }
    if (groupMessage.UpdatedAt is null && groupMessage.DeletedAt is { } deletedAt)
    {
      typeof(AuditableEntity).GetProperty(nameof(AuditableEntity.UpdatedAt))!.SetValue(groupMessage, deletedAt);
    }
    if (groupMessage.Sender is null)
    {
      var sender = Users.FirstOrDefault(user => user.Id == groupMessage.SenderId);
      typeof(GroupMessage).GetProperty(nameof(GroupMessage.Sender))!.SetValue(groupMessage, sender);
    }
    if (groupMessage.ReplyToMessageId is { } replyId && groupMessage.ReplyToMessage is null)
    {
      var replyTarget = Messages.FirstOrDefault(candidate => candidate.Id == replyId);
      if (replyTarget is not null)
      {
        HydrateMessage(replyTarget);
        typeof(GroupMessage).GetProperty(nameof(GroupMessage.ReplyToMessage))!.SetValue(groupMessage, replyTarget);
      }
    }
    return groupMessage;
  }

  private sealed class FakeGroupMessages(World world) : IGroupMessageRepository
  {
    public Task<GroupMessage?> GetByIdAsync(Guid entityId, bool shouldTrackChanges = false, CancellationToken cancellationToken = default) =>
      Task.FromResult(world.Messages.FirstOrDefault(message => message.Id == entityId) is { } found ? world.HydrateMessage(found) : null);

    public Task<List<GroupMessage>> ListEntitiesAsync(int? skipCount, int? takeCount, bool shouldTrackChanges = false, CancellationToken cancellationToken = default) =>
      Task.FromResult(Slice(world.Messages, skipCount, takeCount).Select(world.HydrateMessage).ToList());

    public Task AddAsync(GroupMessage entity, CancellationToken cancellationToken = default)
    {
      world.HydrateMessage(entity);
      world.PendingMessages.Add(entity);
      return Task.CompletedTask;
    }

    public Task AddRangeAsync(IEnumerable<GroupMessage> entities, CancellationToken cancellationToken = default)
    {
      foreach (var entity in entities)
      {
        world.HydrateMessage(entity);
        world.PendingMessages.Add(entity);
      }
      return Task.CompletedTask;
    }

    public void Update(GroupMessage entity)
    {
      if (entity.UpdatedAt is null)
      {
        typeof(AuditableEntity).GetProperty(nameof(AuditableEntity.UpdatedAt))!.SetValue(entity, world.Clock.Now);
      }
    }

    public void Remove(GroupMessage entity)
    {
      world.PendingMessages.Remove(entity);
      world.Messages.Remove(entity);
    }

    public void RemoveRange(IEnumerable<GroupMessage> entities)
    {
      foreach (var entity in entities.ToList())
      {
        world.PendingMessages.Remove(entity);
        world.Messages.Remove(entity);
      }
    }

    public Task<GroupMessage?> GetByClientIdAsync(Guid groupId, Guid senderId, string clientId, CancellationToken cancellationToken = default)
    {
      var match = world.Messages.FirstOrDefault(message =>
        message.GroupId == groupId &&
        message.SenderId == senderId &&
        message.ClientId == clientId);
      return Task.FromResult(match is null ? null : world.HydrateMessage(match));
    }

    public Task<GroupMessage?> GetByIdAndGroupAsync(Guid messageId, Guid groupId, bool shouldTrackChanges = false, CancellationToken cancellationToken = default)
    {
      var match = world.Messages.FirstOrDefault(message => message.Id == messageId && message.GroupId == groupId);
      return Task.FromResult(match is null ? null : world.HydrateMessage(match));
    }

    public Task<int> PurgeOlderThanAsync(DateTimeOffset cutoffTime, CancellationToken cancellationToken = default) => Task.FromResult(0);
  }

  private sealed class FakeGroupRead(World world) : IGroupReadModel
  {
    public Task<IReadOnlyList<GroupListItemResponse>> ListForUserAsync(Guid userId, CancellationToken cancellationToken = default) =>
      Task.FromResult<IReadOnlyList<GroupListItemResponse>>([]);

    public Task<GroupResponse?> GetAsync(Guid groupId, Guid userId, CancellationToken cancellationToken = default) =>
      Task.FromResult(world.Groups.FirstOrDefault(group => group.Id == groupId && group.IsMember(userId))?.ToResponse(world.Groups.First(group => group.Id == groupId).MaxMembers));

    public Task<GroupSnapshotResponse?> GetSnapshotAsync(Guid groupId, Guid userId, DateTimeOffset? messagesSince, int maximumMessages, CancellationToken cancellationToken = default) =>
      Task.FromResult<GroupSnapshotResponse?>(null);

    public Task<IReadOnlyList<GroupMessageDto>> ListMessagesAsync(Guid groupId, DateTimeOffset? since, int maximumMessages, CancellationToken cancellationToken = default)
    {
      IEnumerable<GroupMessage> messageQuery = world.Messages.Where(message => message.GroupId == groupId).Select(world.HydrateMessage);
      if (since is { } sinceTimestamp)
      {
        messageQuery = messageQuery.Where(message => message.CreatedAt > sinceTimestamp);
      }
      var result = messageQuery
        .OrderBy(message => message.CreatedAt)
        .ThenBy(message => message.Id)
        .Take(maximumMessages)
        .Select(message => message.ToChatDto(world.Storage))
        .ToList();
      return Task.FromResult<IReadOnlyList<GroupMessageDto>>(result);
    }

    public Task<CursorPage<GroupMessageDto>> ListMessagesPageAsync(Guid groupId, CursorPosition? cursorPosition, int limit, CancellationToken cancellationToken = default)
    {
      var normalizedLimit = CursorPagination.NormalizeLimit(limit);
      IEnumerable<GroupMessage> messageQuery = world.Messages.Where(message => message.GroupId == groupId).Select(world.HydrateMessage);
      if (cursorPosition is not null)
      {
        messageQuery = messageQuery.Where(message =>
          message.CreatedAt > cursorPosition.SortAt ||
          (message.CreatedAt == cursorPosition.SortAt && message.Id.CompareTo(cursorPosition.Id) > 0));
      }

      var rows = messageQuery
        .OrderBy(message => message.CreatedAt)
        .ThenBy(message => message.Id)
        .Take(normalizedLimit + 1)
        .ToList();

      var page = CursorPagination.ToPage(rows, normalizedLimit, message => new CursorPosition(message.CreatedAt, message.Id));
      return Task.FromResult(new CursorPage<GroupMessageDto>(
        page.Items.Select(message => message.ToChatDto(world.Storage)).ToList(),
        page.NextCursor,
        page.HasMore));
    }
  }
}

public sealed class RecordingGroupChatBroadcaster : IGroupChatBroadcaster
{
  public readonly List<(Guid GroupId, GroupMessageDto Message)> BroadcastMessages = [];
  public readonly List<(Guid GroupId, Guid MessageId, DateTimeOffset DeletedAt)> BroadcastDeletes = [];
  public readonly List<(Guid GroupId, Guid UserId)> RemovedUsers = [];

  public Task BroadcastMessageAsync(Guid groupId, GroupMessageDto message, CancellationToken cancellationToken = default)
  {
    BroadcastMessages.Add((groupId, message));
    return Task.CompletedTask;
  }

  public Task BroadcastMessageDeletedAsync(Guid groupId, Guid messageId, DateTimeOffset deletedAt, CancellationToken cancellationToken = default)
  {
    BroadcastDeletes.Add((groupId, messageId, deletedAt));
    return Task.CompletedTask;
  }

  public Task RemoveUserFromGroupChannelAsync(Guid groupId, Guid userId, CancellationToken cancellationToken = default)
  {
    RemovedUsers.Add((groupId, userId));
    return Task.CompletedTask;
  }
}
