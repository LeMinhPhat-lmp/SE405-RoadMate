using RoadMate.Application.Groups.DTOs.Responses;

namespace RoadMate.Application.Abstractions.Messaging;

public interface IGroupChatBroadcaster
{
  Task BroadcastMessageAsync(Guid groupId, GroupMessageDto message, CancellationToken cancellationToken = default);
  Task BroadcastMessageDeletedAsync(Guid groupId, Guid messageId, DateTimeOffset deletedAt, CancellationToken cancellationToken = default);
  Task RemoveUserFromGroupChannelAsync(Guid groupId, Guid userId, CancellationToken cancellationToken = default);
}
