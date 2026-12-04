using Microsoft.EntityFrameworkCore;
using RoadMate.Application.Abstractions.Identity;
using RoadMate.Application.Abstractions.Persistence;
using RoadMate.Domain.Inventory;

namespace RoadMate.Infrastructure.Persistence.Repositories;

public class TripInventoryRepository(AppDbContext dbContext, ICurrentUser currentUser, TimeProvider timeProvider)
  : SoftDeleteRepositoryBase<TripInventoryItem>(dbContext, currentUser, timeProvider), ITripInventoryRepository
{
  public async Task<IReadOnlyList<TripInventoryItem>> ListByTripAsync(Guid tripId, CancellationToken cancellationToken = default) =>
    await Set.AsNoTracking()
      .Include(inventoryItem => inventoryItem.OwnerUser)
      .Include(inventoryItem => inventoryItem.AssignedToUser)
      .Where(inventoryItem => inventoryItem.Scope == InventoryScope.Personal && inventoryItem.TripId == tripId)
      .OrderBy(inventoryItem => inventoryItem.SortOrder)
      .ThenBy(inventoryItem => inventoryItem.CreatedAt)
      .ThenBy(inventoryItem => inventoryItem.Id)
      .ToListAsync(cancellationToken);

  public async Task<IReadOnlyList<TripInventoryItem>> ListByGroupAsync(
    Guid groupId,
    Guid? assignedToUserId = null,
    InventoryItemStatus? status = null,
    InventoryCategory? category = null,
    CancellationToken cancellationToken = default)
  {
    IQueryable<TripInventoryItem> query = Set.AsNoTracking()
      .Include(inventoryItem => inventoryItem.OwnerUser)
      .Include(inventoryItem => inventoryItem.AssignedToUser)
      .Where(inventoryItem => inventoryItem.Scope == InventoryScope.Shared && inventoryItem.GroupId == groupId);

    if (assignedToUserId is { } requestedAssigneeId)
    {
      query = query.Where(inventoryItem => inventoryItem.AssignedToUserId == requestedAssigneeId);
    }

    if (status is { } requestedStatus)
    {
      query = query.Where(inventoryItem => inventoryItem.Status == requestedStatus);
    }

    if (category is { } requestedCategory)
    {
      query = query.Where(inventoryItem => inventoryItem.Category == requestedCategory);
    }

    return await query
      .OrderBy(inventoryItem => inventoryItem.SortOrder)
      .ThenBy(inventoryItem => inventoryItem.CreatedAt)
      .ThenBy(inventoryItem => inventoryItem.Id)
      .ToListAsync(cancellationToken);
  }

  public Task<int> CountByTripAsync(Guid tripId, CancellationToken cancellationToken = default) =>
    Set.CountAsync(
      inventoryItem => inventoryItem.Scope == InventoryScope.Personal && inventoryItem.TripId == tripId,
      cancellationToken);

  public Task<int> CountByGroupAsync(Guid groupId, CancellationToken cancellationToken = default) =>
    Set.CountAsync(
      inventoryItem => inventoryItem.Scope == InventoryScope.Shared && inventoryItem.GroupId == groupId,
      cancellationToken);

  public async Task<HashSet<string>> GetExistingRuleKeysForTripAsync(Guid tripId, CancellationToken cancellationToken = default)
  {
    var ruleKeys = await Set.AsNoTracking()
      .Where(inventoryItem =>
        inventoryItem.Scope == InventoryScope.Personal &&
        inventoryItem.TripId == tripId &&
        inventoryItem.SuggestionRuleKey != null)
      .Select(inventoryItem => inventoryItem.SuggestionRuleKey!)
      .ToListAsync(cancellationToken);

    return new HashSet<string>(ruleKeys, StringComparer.OrdinalIgnoreCase);
  }

  public async Task<HashSet<string>> GetExistingRuleKeysForGroupAsync(Guid groupId, CancellationToken cancellationToken = default)
  {
    var ruleKeys = await Set.AsNoTracking()
      .Where(inventoryItem =>
        inventoryItem.Scope == InventoryScope.Shared &&
        inventoryItem.GroupId == groupId &&
        inventoryItem.SuggestionRuleKey != null)
      .Select(inventoryItem => inventoryItem.SuggestionRuleKey!)
      .ToListAsync(cancellationToken);

    return new HashSet<string>(ruleKeys, StringComparer.OrdinalIgnoreCase);
  }

  public async Task<IReadOnlyList<TripInventoryItem>> ListSharedAssignedToMemberAsync(
    Guid groupId,
    Guid memberUserId,
    bool shouldTrackChanges = false,
    CancellationToken cancellationToken = default) =>
    await Query(shouldTrackChanges)
      .Where(inventoryItem =>
        inventoryItem.Scope == InventoryScope.Shared &&
        inventoryItem.GroupId == groupId &&
        inventoryItem.AssignedToUserId == memberUserId)
      .ToListAsync(cancellationToken);
}
