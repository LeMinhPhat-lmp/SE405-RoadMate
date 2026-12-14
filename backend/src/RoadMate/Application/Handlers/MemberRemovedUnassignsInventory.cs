using RoadMate.Application.Abstractions.Messaging;
using RoadMate.Application.Abstractions.Persistence;
using RoadMate.Domain.Events;

namespace RoadMate.Application.Handlers;

/// <summary>A member left or was removed: unassign their shared gear in-transaction so the leader can reassign it.</summary>
public sealed class MemberRemovedUnassignsInventory(
  ITripInventoryRepository tripInventoryRepository) : IDomainEventHandler<MemberRemovedFromGroup>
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

    assignedItems[0].RecordUnassignedBatch(
      memberRemovedEvent.GroupId,
      memberRemovedEvent.UserId,
      assignedItems.Count,
      memberRemovedEvent.OccurredAt);
  }
}
