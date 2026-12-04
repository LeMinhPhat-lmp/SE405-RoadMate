using RoadMate.Application.Groups.DTOs.Responses;
using RoadMate.Domain.Common;
using RoadMate.Domain.Groups;

namespace RoadMate.Application.Groups.Interfaces;

public interface IGroupMessageDispatcher
{
  Task<Result> VerifyImageUploadedAsync(string mediaPath, CancellationToken cancellationToken = default);
  GroupMessageDto MapToDto(GroupMessage groupMessage, Group group, GroupMessage? replyTarget = null);
  Task BroadcastAndNotifyNewMessageAsync(Group group, GroupMessage groupMessage, GroupMessageDto messageDto, CancellationToken cancellationToken = default);
  Task BroadcastDeletedAsync(Guid groupId, Guid messageId, DateTimeOffset deletedAt, CancellationToken cancellationToken = default);
}
