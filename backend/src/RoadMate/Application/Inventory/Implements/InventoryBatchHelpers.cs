using RoadMate.Application.Inventory.DTOs.Requests;
using RoadMate.Domain.Common;
using RoadMate.Domain.Groups;
using RoadMate.Domain.Inventory;

namespace RoadMate.Application.Inventory.Implements;

internal sealed record ParsedBatchEntry(
  InventoryScope Scope,
  InventoryCategory Category,
  string Name,
  int Quantity,
  string? Unit,
  bool IsEssential,
  string? Notes,
  int SortOrder,
  string? SuggestionRuleKey);

internal static class InventoryBatchHelpers
{
  public static Result<IReadOnlyList<ParsedBatchEntry>> ParseBatchEntries(BulkAddInventoryItemsRequest request)
  {
    if (request.Items is null || request.Items.Count == 0)
    {
      return InventoryErrors.InvalidBatch;
    }

    if (!string.IsNullOrWhiteSpace(request.Scope) && !EnumWire.TryParse<InventoryScope>(request.Scope.Trim(), out _))
    {
      return InventoryErrors.InvalidScope;
    }

    var parsedEntries = new List<ParsedBatchEntry>(request.Items.Count);
    foreach (var itemEntry in request.Items)
    {
      var effectiveScopeText = string.IsNullOrWhiteSpace(itemEntry.Scope)
        ? (string.IsNullOrWhiteSpace(request.Scope) ? "personal" : request.Scope.Trim())
        : itemEntry.Scope.Trim();

      if (!EnumWire.TryParse<InventoryScope>(effectiveScopeText, out var parsedScope))
      {
        return InventoryErrors.InvalidScope;
      }

      if (!EnumWire.TryParse<InventoryCategory>(itemEntry.Category?.Trim(), out var parsedCategory))
      {
        return InventoryErrors.InvalidCategory;
      }

      var normalizedRuleKey = string.IsNullOrWhiteSpace(itemEntry.SuggestionRuleKey)
        ? null
        : itemEntry.SuggestionRuleKey.Trim();

      parsedEntries.Add(new ParsedBatchEntry(
        parsedScope,
        parsedCategory,
        itemEntry.Name,
        itemEntry.Quantity,
        itemEntry.Unit,
        itemEntry.IsEssential,
        itemEntry.Notes,
        itemEntry.SortOrder,
        normalizedRuleKey));
    }

    return parsedEntries;
  }

  public static Result<(List<TripInventoryItem> CreatedItems, int SkippedDuplicateCount)> BuildDeduplicatedItems(
    IEnumerable<ParsedBatchEntry> parsedEntries,
    ISet<string> existingRuleKeys,
    int existingActiveCount,
    Func<ParsedBatchEntry, Result<TripInventoryItem>> createItemFactory)
  {
    var seenInBatch = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
    var createdItems = new List<TripInventoryItem>();
    var skippedDuplicateCount = 0;

    foreach (var parsedEntry in parsedEntries)
    {
      // Validate item fields before deduplication so invalid payloads are never silently ignored.
      var createResult = createItemFactory(parsedEntry);
      if (createResult.IsFailure)
      {
        return createResult.Error;
      }

      if (parsedEntry.SuggestionRuleKey is { } ruleKey)
      {
        if (existingRuleKeys.Contains(ruleKey) || !seenInBatch.Add(ruleKey))
        {
          skippedDuplicateCount++;
          continue;
        }
      }

      createdItems.Add(createResult.Value);
    }

    if (existingActiveCount + createdItems.Count > TripInventoryItem.MaxActiveItemsPerContainer)
    {
      return InventoryErrors.LimitReached;
    }

    return (createdItems, skippedDuplicateCount);
  }

  public static Result<(bool ShouldUpdateAssignee, Guid? NewAssigneeId)> AuthorizeSharedUpdate(
    TripInventoryItem inventoryItem,
    Group group,
    Guid actorUserId,
    UpdateInventoryItemRequest request)
  {
    if (!group.IsMember(actorUserId)) return InventoryErrors.Forbidden;

    var isLeader = group.LeaderId == actorUserId;
    var isCreator = inventoryItem.OwnerUserId == actorUserId;
    var isAssignee = inventoryItem.AssignedToUserId == actorUserId;

    var hasAssigneeDirective = request.ClearAssignee || request.AssignedToUserId.HasValue;
    var requestedNewAssigneeId = request.ClearAssignee ? (Guid?)null : request.AssignedToUserId;
    var isChangingAssignee = request.ClearAssignee ||
      (request.AssignedToUserId.HasValue && request.AssignedToUserId.Value != inventoryItem.AssignedToUserId);

    if (hasAssigneeDirective && isChangingAssignee && !isLeader)
    {
      return InventoryErrors.Forbidden;
    }

    var isChangingDetails =
      request.Category is not null ||
      request.Name is not null ||
      request.Quantity.HasValue ||
      request.Unit is not null ||
      request.IsEssential.HasValue ||
      request.Notes is not null ||
      request.SortOrder.HasValue;

    if (isChangingDetails && !isLeader && !isCreator)
    {
      return InventoryErrors.Forbidden;
    }

    if (!isLeader && !isCreator && !isAssignee)
    {
      return InventoryErrors.Forbidden;
    }

    if (hasAssigneeDirective && requestedNewAssigneeId is { } targetUserId && !group.IsMember(targetUserId))
    {
      return InventoryErrors.AssigneeNotInGroup;
    }

    return (hasAssigneeDirective, requestedNewAssigneeId);
  }
}
