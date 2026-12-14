using RoadMate.Application.Abstractions.Messaging;
using RoadMate.Application.Abstractions.Persistence;
using RoadMate.Domain.Events;
using RoadMate.Domain.Groups;

namespace RoadMate.Application.Handlers;

/// <summary>Post-commit notification: alert the group leader when shared gear was unassigned after a member left.</summary>
public sealed class SharedInventoryUnassignedNotifiesLeader(
  IGroupRepository groupRepository,
  IPushNotifier pushNotifier) : IPostCommitDomainEventHandler<SharedInventoryUnassigned>
{
  public async Task HandleAfterCommitAsync(SharedInventoryUnassigned unassignedEvent, CancellationToken cancellationToken)
  {
    var group = await groupRepository.GetWithMembersAsync(unassignedEvent.GroupId, cancellationToken);
    if (group is null ||
        group.Status == GroupStatus.Closed ||
        group.Members.Count == 0 ||
        group.LeaderId == unassignedEvent.RemovedUserId)
    {
      return;
    }

    await pushNotifier.NotifyUsersAsync(
      [group.LeaderId],
      new PushContent(
        "Đồ dùng chung cần phân công lại",
        $"Có {unassignedEvent.UnassignedCount} vật dụng dùng chung trong nhóm {group.Name} vừa được bỏ phân công.",
        new Dictionary<string, string>
        {
          ["type"] = "inventory_unassigned",
          ["groupId"] = group.Id.ToString(),
          ["unassignedCount"] = unassignedEvent.UnassignedCount.ToString()
        }),
      cancellationToken);
  }
}
