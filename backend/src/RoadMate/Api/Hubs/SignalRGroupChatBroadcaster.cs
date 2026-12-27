using Microsoft.AspNetCore.SignalR;
using RoadMate.Application.Abstractions.Messaging;
using RoadMate.Application.Groups.DTOs.Responses;

namespace RoadMate.Api.Hubs;

public sealed class SignalRGroupChatBroadcaster(
  IHubContext<GroupChatHub> hubContext,
  GroupChatConnectionRegistry groupChatConnectionRegistry,
  TimeProvider timeProvider) : IGroupChatBroadcaster
{
  public Task BroadcastMessageAsync(Guid groupId, GroupMessageDto message, CancellationToken cancellationToken = default) =>
    hubContext.Clients.Group(GroupChatHub.ChannelName(groupId))
      .SendAsync("MessageReceived", message, cancellationToken);

  public Task BroadcastMessageDeletedAsync(Guid groupId, Guid messageId, DateTimeOffset deletedAt, CancellationToken cancellationToken = default) =>
    hubContext.Clients.Group(GroupChatHub.ChannelName(groupId))
      .SendAsync("MessageDeleted", new { groupId, messageId, deletedAt }, cancellationToken);

  public async Task RemoveUserFromGroupChannelAsync(Guid groupId, Guid userId, CancellationToken cancellationToken = default)
  {
    var connectionIds = groupChatConnectionRegistry.DetachUserFromGroup(groupId, userId);
    var channelName = GroupChatHub.ChannelName(groupId);
    foreach (var connectionId in connectionIds)
    {
      await hubContext.Groups.RemoveFromGroupAsync(connectionId, channelName, cancellationToken);
    }

    if (connectionIds.Count > 0)
    {
      await hubContext.Clients.Group(channelName).SendAsync(
        "MemberPresenceChanged",
        new { groupId, userId, isOnline = false, timestamp = timeProvider.GetUtcNow() },
        cancellationToken);
    }

    await hubContext.Clients.User(userId.ToString())
      .SendAsync("RemovedFromGroup", new { groupId }, cancellationToken);
  }
}
