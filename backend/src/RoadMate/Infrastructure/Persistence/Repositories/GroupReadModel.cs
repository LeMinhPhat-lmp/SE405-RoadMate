using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using RoadMate.Application.Abstractions.Persistence;
using RoadMate.Application.Abstractions.Storage;
using RoadMate.Application.Common;
using RoadMate.Application.Groups;
using RoadMate.Application.Groups.DTOs.Responses;
using RoadMate.Application.Groups.Mappers;
using RoadMate.Domain.Common;
using RoadMate.Domain.Groups;

namespace RoadMate.Infrastructure.Persistence.Repositories;

public class GroupReadModel(AppDbContext dbContext, IMediaStorage mediaStorage) : IGroupReadModel
{
  public async Task<IReadOnlyList<GroupListItemResponse>> ListForUserAsync(Guid userId, CancellationToken cancellationToken = default)
  {
    var groups = await dbContext.Groups.AsNoTracking()
      .Where(group => group.Members.Any(groupMember => groupMember.UserId == userId) && group.Status != GroupStatus.Closed)
      .OrderByDescending(group => group.CreatedAt).ThenByDescending(group => group.Id)
      .Select(group => new
      {
        group.Id,
        group.Name,
        group.Status,
        Role = group.Members.Where(member => member.UserId == userId).Select(member => member.Role).First(),
        MemberCount = group.Members.Count,
        group.DepartAt,
        LastMessage = dbContext.GroupMessages.Where(m => m.GroupId == group.Id && m.DeletedAt == null)
          .OrderByDescending(m => m.CreatedAt).ThenByDescending(m => m.Id)
          .Select(m => new MessagePreview(m.Id, m.SenderId, m.Sender!.Name,
            m.Text == null ? (m.Type == GroupMessageType.Image ? "Ảnh" : "Vị trí") :
              (m.Text.Length > 90 ? m.Text.Substring(0, 90) : m.Text), m.CreatedAt)).FirstOrDefault()
      })
      .ToListAsync(cancellationToken);
    return groups.Select(group => new GroupListItemResponse(group.Id, group.Name, EnumWire.ToWire(group.Status), EnumWire.ToWire(group.Role),
      group.MemberCount, group.DepartAt.ToWire(), group.LastMessage)).ToList();
  }

  public async Task<GroupResponse?> GetAsync(Guid groupId, Guid userId, CancellationToken cancellationToken = default)
  {
    var group = await Load(groupId, cancellationToken);
    return group is not null && group.IsMember(userId) ? group.ToDto(group.MaxMembers) : null;
  }

  public async Task<GroupSnapshotResponse?> GetSnapshotAsync(Guid groupId, Guid userId, DateTimeOffset? since, int maximumMessages, CancellationToken cancellationToken = default)
  {
    var group = await Load(groupId, cancellationToken);
    if (group is null || !group.IsMember(userId)) return null;
    var groupMessages = since is null ? [] : await ListSnapshotMessagesAsync(groupId, since, maximumMessages, cancellationToken);
    return new GroupSnapshotResponse(group.Id, EnumWire.ToWire(group.Status), group.DepartAt.ToWire(), group.ToMemberDtos(), groupMessages.ToList());
  }

  public async Task<IReadOnlyList<GroupMessageDto>> ListMessagesAsync(Guid groupId, DateTimeOffset? since, int maximumMessages, CancellationToken cancellationToken = default)
  {
    var messageQuery = BaseMessageQuery(groupId);
    if (since is { } sinceTimestamp) messageQuery = messageQuery.Where(groupMessage => groupMessage.CreatedAt > sinceTimestamp);
    var groupMessages = await messageQuery
      .OrderBy(groupMessage => groupMessage.CreatedAt)
      .ThenBy(groupMessage => groupMessage.Id)
      .Take(maximumMessages)
      .ToListAsync(cancellationToken);

    return groupMessages.Select(groupMessage => groupMessage.ToChatDto(mediaStorage)).ToList();
  }

  public async Task<CursorPage<GroupMessageDto>> ListMessagesPageAsync(Guid groupId, CursorPosition? cursorPosition, int limit, CancellationToken cancellationToken = default)
  {
    var normalizedLimit = CursorPagination.NormalizeLimit(limit);
    var messageQuery = BaseMessageQuery(groupId);

    if (cursorPosition is not null)
    {
      var cursorSortAt = cursorPosition.SortAt;
      var cursorId = cursorPosition.Id;
      messageQuery = messageQuery.Where(groupMessage => groupMessage.CreatedAt > cursorSortAt || (groupMessage.CreatedAt == cursorSortAt && groupMessage.Id.CompareTo(cursorId) > 0));
    }

    var groupMessages = await messageQuery
      .OrderBy(groupMessage => groupMessage.CreatedAt)
      .ThenBy(groupMessage => groupMessage.Id)
      .Take(normalizedLimit + 1)
      .ToListAsync(cancellationToken);

    var messagePage = CursorPagination.ToPage(groupMessages, normalizedLimit, groupMessage => new CursorPosition(groupMessage.CreatedAt, groupMessage.Id));
    return new CursorPage<GroupMessageDto>(
      messagePage.Items.Select(groupMessage => groupMessage.ToChatDto(mediaStorage)).ToList(),
      messagePage.NextCursor,
      messagePage.HasMore);
  }

  private async Task<IReadOnlyList<GroupMessageResponse>> ListSnapshotMessagesAsync(Guid groupId, DateTimeOffset? since, int maximumMessages, CancellationToken cancellationToken)
  {
    var messageQuery = dbContext.GroupMessages.AsNoTracking()
      .Include(groupMessage => groupMessage.Sender)
      .Where(groupMessage => groupMessage.GroupId == groupId && groupMessage.DeletedAt == null);

    if (since is { } sinceTimestamp) messageQuery = messageQuery.Where(groupMessage => groupMessage.CreatedAt > sinceTimestamp);

    return (await messageQuery
      .OrderBy(groupMessage => groupMessage.CreatedAt)
      .ThenBy(groupMessage => groupMessage.Id)
      .Take(maximumMessages)
      .ToListAsync(cancellationToken))
      .Select(groupMessage => groupMessage.ToDto())
      .ToList();
  }

  private IQueryable<GroupMessage> BaseMessageQuery(Guid groupId) =>
    dbContext.GroupMessages.AsNoTracking()
      .Include(groupMessage => groupMessage.Sender)
      .Include(groupMessage => groupMessage.ReplyToMessage)
        .ThenInclude(replyTarget => replyTarget!.Sender)
      .Where(groupMessage => groupMessage.GroupId == groupId);

  private Task<Group?> Load(Guid groupId, CancellationToken cancellationToken) =>
    dbContext.Groups.AsNoTracking().Include(group => group.Members).ThenInclude(groupMember => groupMember.User).AsSplitQuery().FirstOrDefaultAsync(group => group.Id == groupId, cancellationToken);
}
