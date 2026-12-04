using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.DependencyInjection;
using RoadMate.Application.Abstractions.Persistence;
using RoadMate.Domain.Abstractions;
using RoadMate.Domain.Inventory;

namespace RoadMate.Tests.TestKit;

public sealed partial class World
{
  public readonly List<TripInventoryItem> InventoryItems = [];

  private void RegisterInventoryFakes(IServiceCollection services)
  {
    services.AddScoped<ITripInventoryRepository>(_ => new FakeTripInventoryRepository(this));
  }

  private sealed class FakeTripInventoryRepository(World world) : ITripInventoryRepository
  {
    private IEnumerable<TripInventoryItem> Active => world.InventoryItems.Where(inventoryItem => !inventoryItem.IsDeleted);

    public Task<TripInventoryItem?> GetByIdAsync(Guid entityId, bool shouldTrackChanges = false, CancellationToken cancellationToken = default) =>
      Task.FromResult(Hydrate(Active.FirstOrDefault(inventoryItem => inventoryItem.Id == entityId)));

    public Task<List<TripInventoryItem>> ListEntitiesAsync(int? skipCount, int? takeCount, bool shouldTrackChanges = false, CancellationToken cancellationToken = default) =>
      Task.FromResult(Slice(Active, skipCount, takeCount).Select(inventoryItem => Hydrate(inventoryItem)!).ToList());

    public Task AddAsync(TripInventoryItem entity, CancellationToken cancellationToken = default)
    {
      StampAudit(entity, isNew: true);
      world.InventoryItems.Add(entity);
      return Task.CompletedTask;
    }

    public Task AddRangeAsync(IEnumerable<TripInventoryItem> entities, CancellationToken cancellationToken = default)
    {
      foreach (var entity in entities)
      {
        StampAudit(entity, isNew: true);
        world.InventoryItems.Add(entity);
      }
      return Task.CompletedTask;
    }

    public void Update(TripInventoryItem entity) => StampAudit(entity, isNew: false);

    public void Remove(TripInventoryItem entity) => world.InventoryItems.Remove(entity);

    public void RemoveRange(IEnumerable<TripInventoryItem> entities)
    {
      foreach (var entity in entities.ToList())
      {
        world.InventoryItems.Remove(entity);
      }
    }

    public void Delete(TripInventoryItem entity)
    {
      entity.SoftDelete(Guid.Empty, world.Clock.Now);
      StampAudit(entity, isNew: false);
    }

    public void DeleteRange(IEnumerable<TripInventoryItem> entities)
    {
      foreach (var entity in entities)
      {
        entity.SoftDelete(Guid.Empty, world.Clock.Now);
        StampAudit(entity, isNew: false);
      }
    }

    public Task<IReadOnlyList<TripInventoryItem>> ListByTripAsync(Guid tripId, CancellationToken cancellationToken = default) =>
      Task.FromResult<IReadOnlyList<TripInventoryItem>>(Active
        .Where(inventoryItem => inventoryItem.Scope == InventoryScope.Personal && inventoryItem.TripId == tripId)
        .OrderBy(inventoryItem => inventoryItem.SortOrder)
        .ThenBy(inventoryItem => inventoryItem.CreatedAt)
        .ThenBy(inventoryItem => inventoryItem.Id)
        .Select(inventoryItem => Hydrate(inventoryItem)!)
        .ToList());

    public Task<IReadOnlyList<TripInventoryItem>> ListByGroupAsync(
      Guid groupId,
      Guid? assignedToUserId = null,
      InventoryItemStatus? status = null,
      InventoryCategory? category = null,
      CancellationToken cancellationToken = default)
    {
      var query = Active.Where(inventoryItem => inventoryItem.Scope == InventoryScope.Shared && inventoryItem.GroupId == groupId);
      if (assignedToUserId is { } requestedAssigneeId) query = query.Where(inventoryItem => inventoryItem.AssignedToUserId == requestedAssigneeId);
      if (status is { } requestedStatus) query = query.Where(inventoryItem => inventoryItem.Status == requestedStatus);
      if (category is { } requestedCategory) query = query.Where(inventoryItem => inventoryItem.Category == requestedCategory);

      return Task.FromResult<IReadOnlyList<TripInventoryItem>>(query
        .OrderBy(inventoryItem => inventoryItem.SortOrder)
        .ThenBy(inventoryItem => inventoryItem.CreatedAt)
        .ThenBy(inventoryItem => inventoryItem.Id)
        .Select(inventoryItem => Hydrate(inventoryItem)!)
        .ToList());
    }

    public Task<int> CountByTripAsync(Guid tripId, CancellationToken cancellationToken = default) =>
      Task.FromResult(Active.Count(inventoryItem => inventoryItem.Scope == InventoryScope.Personal && inventoryItem.TripId == tripId));

    public Task<int> CountByGroupAsync(Guid groupId, CancellationToken cancellationToken = default) =>
      Task.FromResult(Active.Count(inventoryItem => inventoryItem.Scope == InventoryScope.Shared && inventoryItem.GroupId == groupId));

    public Task<HashSet<string>> GetExistingRuleKeysForTripAsync(Guid tripId, CancellationToken cancellationToken = default)
    {
      var ruleKeys = Active
        .Where(inventoryItem =>
          inventoryItem.Scope == InventoryScope.Personal &&
          inventoryItem.TripId == tripId &&
          inventoryItem.SuggestionRuleKey is not null)
        .Select(inventoryItem => inventoryItem.SuggestionRuleKey!);

      return Task.FromResult(new HashSet<string>(ruleKeys, StringComparer.OrdinalIgnoreCase));
    }

    public Task<HashSet<string>> GetExistingRuleKeysForGroupAsync(Guid groupId, CancellationToken cancellationToken = default)
    {
      var ruleKeys = Active
        .Where(inventoryItem =>
          inventoryItem.Scope == InventoryScope.Shared &&
          inventoryItem.GroupId == groupId &&
          inventoryItem.SuggestionRuleKey is not null)
        .Select(inventoryItem => inventoryItem.SuggestionRuleKey!);

      return Task.FromResult(new HashSet<string>(ruleKeys, StringComparer.OrdinalIgnoreCase));
    }

    public Task<IReadOnlyList<TripInventoryItem>> ListSharedAssignedToMemberAsync(
      Guid groupId,
      Guid memberUserId,
      bool shouldTrackChanges = false,
      CancellationToken cancellationToken = default) =>
      Task.FromResult<IReadOnlyList<TripInventoryItem>>(Active
        .Where(inventoryItem =>
          inventoryItem.Scope == InventoryScope.Shared &&
          inventoryItem.GroupId == groupId &&
          inventoryItem.AssignedToUserId == memberUserId)
        .Select(inventoryItem => Hydrate(inventoryItem)!)
        .ToList());

    private void StampAudit(TripInventoryItem entity, bool isNew)
    {
      if (entity.CreatedAt == default)
      {
        typeof(AuditableEntity).GetProperty(nameof(AuditableEntity.CreatedAt))!.SetValue(entity, world.Clock.Now);
        typeof(AuditableEntity).GetProperty(nameof(AuditableEntity.CreatedBy))!.SetValue(entity, entity.OwnerUserId);
      }

      if (!isNew && entity.UpdatedAt is null)
      {
        typeof(AuditableEntity).GetProperty(nameof(AuditableEntity.UpdatedAt))!.SetValue(entity, world.Clock.Now);
      }
    }

    private TripInventoryItem? Hydrate(TripInventoryItem? inventoryItem)
    {
      if (inventoryItem is null) return null;
      typeof(TripInventoryItem).GetProperty(nameof(TripInventoryItem.OwnerUser))!
        .SetValue(inventoryItem, world.Users.FirstOrDefault(user => user.Id == inventoryItem.OwnerUserId));
      typeof(TripInventoryItem).GetProperty(nameof(TripInventoryItem.AssignedToUser))!
        .SetValue(inventoryItem, inventoryItem.AssignedToUserId is { } assigneeId
          ? world.Users.FirstOrDefault(user => user.Id == assigneeId)
          : null);
      return inventoryItem;
    }
  }
}
