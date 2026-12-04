using RoadMate.Application.Abstractions.Messaging;
using RoadMate.Domain.Events;

namespace RoadMate.Application.Handlers;

/// <summary>A member left or was removed: remove their active SignalR connections from the group chat channel.</summary>
public sealed class MemberRemovedLeavesGroupChat(IGroupChatBroadcaster groupChatBroadcaster)
  : IDomainEventHandler<MemberRemovedFromGroup>
{
  public Task HandleAsync(MemberRemovedFromGroup memberRemovedEvent, CancellationToken cancellationToken) =>
    groupChatBroadcaster.RemoveUserFromGroupChannelAsync(
      memberRemovedEvent.GroupId,
      memberRemovedEvent.UserId,
      cancellationToken);
}
