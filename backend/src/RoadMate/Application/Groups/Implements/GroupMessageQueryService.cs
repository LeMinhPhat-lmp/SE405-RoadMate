using Microsoft.Extensions.Options;
using RoadMate.Application.Abstractions.Persistence;
using RoadMate.Application.Common;
using RoadMate.Application.Groups.DTOs.Responses;
using RoadMate.Application.Groups.Interfaces;
using RoadMate.Application.Shared;
using RoadMate.Domain.Common;
using RoadMate.Domain.Groups;

namespace RoadMate.Application.Groups.Implements;

public sealed class GroupMessageQueryService(
  IGroupRepository groupRepository,
  IGroupReadModel groupReadModel,
  IOptions<GroupOptions> groupOptions) : IGroupMessageQueryService
{
  private const int DefaultPageLimit = 30;
  private const int MaxPageLimit = 50;

  public async Task<Result<List<GroupMessageDto>>> ListMessagesAsync(
    Guid userId,
    Guid groupId,
    DateTime? since,
    CancellationToken cancellationToken = default)
  {
    var group = await groupRepository.GetWithMembersAsync(groupId, cancellationToken);
    if (group is null || !group.IsMember(userId)) return GroupErrors.NotFound;

    var messages = await groupReadModel.ListMessagesAsync(
      groupId,
      since.ToUtcOffset(),
      groupOptions.Value.MaxMessagesPerPoll,
      cancellationToken);
    return messages.ToList();
  }

  public async Task<Result<CursorPageResponse<GroupMessageDto>>> ListMessagesPageAsync(
    Guid userId,
    Guid groupId,
    string? cursor,
    int? limit,
    CancellationToken cancellationToken = default)
  {
    if (!CursorPosition.TryDecode(cursor, out var cursorPosition)) return CursorPagination.InvalidCursor;

    var group = await groupRepository.GetWithMembersAsync(groupId, cancellationToken);
    if (group is null || !group.IsMember(userId)) return GroupErrors.NotFound;

    var normalizedLimit = Math.Min(CursorPagination.NormalizeLimit(limit ?? DefaultPageLimit), MaxPageLimit);
    var messagePage = await groupReadModel.ListMessagesPageAsync(groupId, cursorPosition, normalizedLimit, cancellationToken);
    return new CursorPageResponse<GroupMessageDto>(messagePage.Items, messagePage.NextCursor, messagePage.HasMore);
  }
}
