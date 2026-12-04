using RoadMate.Application.Abstractions.Messaging;
using RoadMate.Application.Abstractions.Persistence;
using RoadMate.Domain.Events;
using RoadMate.Domain.Groups;

namespace RoadMate.Application.Handlers;

/// <summary>A member left or was removed: unassign their shared gear so the leader can reassign it.</summary>
public sealed class MemberRemovedUnassignsInventory(
  ITripInventoryRepository tripInventoryRepository,
  IGroupRepository groupRepository,
  IPushNotifier pushNotifier) : IDomainEventHandler<MemberRemovedFromGroup>
{
  public async Task HandleAsync(MemberRemovedFromGroup memberRemovedEvent, CancellationToken cancellationToken)
  {
    var assignedItems = await tripInventoryRepository.ListSharedAssignedToMemberAsync(
      memberRemovedEvent.GroupId,
      memberRemovedEvent.UserId,
      shouldTrackChanges: true,
      cancellationToken);

    if (assignedItems.Count == 0)
    {
      return;
    }

    foreach (var inventoryItem in assignedItems)
    {
      inventoryItem.UnassignOnMemberRemoved();
    }

    var group = await groupRepository.GetWithMembersAsync(memberRemovedEvent.GroupId, cancellationToken);
    if (group is not null &&
        group.Status != GroupStatus.Closed &&
        group.Members.Count > 0 &&
        group.LeaderId != memberRemovedEvent.UserId)
    {
      await pushNotifier.NotifyUsersAsync(
        [group.LeaderId],
        new PushContent(
          "Đồ dùng chung cần phân công lại",
          $"Có {assignedItems.Count} vật dụng dùng chung trong nhóm {group.Name} vừa được bỏ phân công.",
          new Dictionary<string, string>
          {
            ["type"] = "inventory_unassigned",
            ["groupId"] = group.Id.ToString(),
            ["unassignedCount"] = assignedItems.Count.ToString()
          }),
        cancellationToken);
    }
  }
}
