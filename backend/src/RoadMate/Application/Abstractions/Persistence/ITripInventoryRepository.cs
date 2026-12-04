using RoadMate.Domain.Inventory;

namespace RoadMate.Application.Abstractions.Persistence;

public interface ITripInventoryRepository : IGenericRepository<TripInventoryItem>, ISoftDeleteRepository<TripInventoryItem>
{
  Task<IReadOnlyList<TripInventoryItem>> ListByTripAsync(Guid tripId, CancellationToken cancellationToken = default);

  Task<IReadOnlyList<TripInventoryItem>> ListByGroupAsync(
    Guid groupId,
    Guid? assignedToUserId = null,
    InventoryItemStatus? status = null,
    InventoryCategory? category = null,
    CancellationToken cancellationToken = default);

  Task<int> CountByTripAsync(Guid tripId, CancellationToken cancellationToken = default);

  Task<int> CountByGroupAsync(Guid groupId, CancellationToken cancellationToken = default);

  Task<HashSet<string>> GetExistingRuleKeysForTripAsync(Guid tripId, CancellationToken cancellationToken = default);

  Task<HashSet<string>> GetExistingRuleKeysForGroupAsync(Guid groupId, CancellationToken cancellationToken = default);

  Task<IReadOnlyList<TripInventoryItem>> ListSharedAssignedToMemberAsync(
    Guid groupId,
    Guid memberUserId,
    bool shouldTrackChanges = false,
    CancellationToken cancellationToken = default);
}
