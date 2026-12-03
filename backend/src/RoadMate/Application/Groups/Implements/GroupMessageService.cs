using Microsoft.Extensions.Options;
using RoadMate.Application.Abstractions.Messaging;
using RoadMate.Application.Abstractions.Persistence;
using RoadMate.Application.Common;
using RoadMate.Application.Groups.DTOs.Requests;
using RoadMate.Application.Groups.DTOs.Responses;
using RoadMate.Application.Groups.Interfaces;
using RoadMate.Application.Shared;
using RoadMate.Domain.Common;
using RoadMate.Domain.Groups;

namespace RoadMate.Application.Groups.Implements;

public class GroupMessageService(IGroupRepository groupRepository, IGroupMessageRepository groupMessageRepository, IGroupReadModel groupReadModel, IUnitOfWork unitOfWork, IPushNotifier pushNotifier,
  IOptions<GroupOptions> groupOptions, TimeProvider timeProvider) : IGroupMessageService
{
  public async Task<Result<GroupMessageResponse>> SendMessageAsync(Guid userId, Guid groupId, SendGroupMessageRequest request, CancellationToken cancellationToken)
  {
    var group = await groupRepository.GetWithMembersAsync(groupId, cancellationToken);
    if (group is null || !group.IsMember(userId)) return GroupErrors.NotFound;
    var postMessageResult = group.PostQuickMessage(userId, request.QuickType);
    if (postMessageResult.IsFailure) return postMessageResult.Error;
    await groupMessageRepository.AddAsync(postMessageResult.Value, cancellationToken);
    await unitOfWork.SaveChangesAsync(cancellationToken);

    var senderName = group.MemberOf(userId)?.User?.Name ?? "";
    var quickMessageLabel = QuickMessages.Label(request.QuickType);
    if (QuickMessages.PushesToGroup(request.QuickType))
    {
      var otherMemberUserIds = group.Members.Where(groupMember => groupMember.UserId != userId).Select(groupMember => groupMember.UserId).ToList();
      await pushNotifier.NotifyUsersAsync(otherMemberUserIds, new PushContent($"RoadMate nhóm: {quickMessageLabel}", $"{senderName}: {quickMessageLabel}",
        new Dictionary<string, string> { ["type"] = "group_message", ["groupId"] = groupId.ToString(), ["quickType"] = request.QuickType, ["senderName"] = senderName }), cancellationToken);
    }
    return new GroupMessageResponse(postMessageResult.Value.Id, userId, senderName, request.QuickType, quickMessageLabel, postMessageResult.Value.CreatedAt == default ? timeProvider.GetUtcNow() : postMessageResult.Value.CreatedAt);
  }

  public async Task<Result<List<GroupMessageResponse>>> ListMessagesAsync(Guid userId, Guid groupId, DateTime? since, CancellationToken cancellationToken)
  {
    var group = await groupRepository.GetWithMembersAsync(groupId, cancellationToken);
    if (group is null || !group.IsMember(userId)) return GroupErrors.NotFound;
    return (await groupReadModel.ListMessagesAsync(groupId, since.ToUtcOffset(), groupOptions.Value.MaxMessagesPerPoll, cancellationToken)).ToList();
  }

  public async Task<Result<CursorPageResponse<GroupMessageResponse>>> ListMessagesPageAsync(Guid userId, Guid groupId, string? cursor, int? limit, CancellationToken cancellationToken)
  {
    if (!CursorPosition.TryDecode(cursor, out var cursorPosition)) return CursorPagination.InvalidCursor;
    var group = await groupRepository.GetWithMembersAsync(groupId, cancellationToken);
    if (group is null || !group.IsMember(userId)) return GroupErrors.NotFound;
    var messagePage = await groupReadModel.ListMessagesPageAsync(groupId, cursorPosition, CursorPagination.NormalizeLimit(limit), cancellationToken);
    return new CursorPageResponse<GroupMessageResponse>(messagePage.Items, messagePage.NextCursor, messagePage.HasMore);
  }
}
