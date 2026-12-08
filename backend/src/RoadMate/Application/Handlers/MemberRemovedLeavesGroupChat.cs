using RoadMate.Application.Abstractions.Messaging;
using RoadMate.Domain.Events;

namespace RoadMate.Application.Handlers;

/// <summary>A member left or was removed: remove their active SignalR connections from the group chat channel after commit.</summary>
public sealed class MemberRemovedLeavesGroupChat(IGroupChatBroadcaster groupChatBroadcaster)
  : IPostCommitDomainEventHandler<MemberRemovedFromGroup>
{
  public Task HandleAfterCommitAsync(MemberRemovedFromGroup memberRemovedEvent, CancellationToken cancellationToken) =>
    groupChatBroadcaster.RemoveUserFromGroupChannelAsync(
      memberRemovedEvent.GroupId,
      memberRemovedEvent.UserId,
      cancellationToken);
}
