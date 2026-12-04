using RoadMate.Application.Inventory.DTOs.Responses;
using RoadMate.Domain.Common;
using RoadMate.Domain.Inventory;

namespace RoadMate.Application.Inventory.Mappers;

public static class InventoryMappers
{
  public static InventoryItemResponse ToResponse(
    this TripInventoryItem inventoryItem,
    string? ownerNameOverride = null,
    string? assignedToNameOverride = null) =>
    new(
      inventoryItem.Id,
      EnumWire.ToWire(inventoryItem.Scope),
      inventoryItem.TripId,
      inventoryItem.GroupId,
      inventoryItem.OwnerUserId,
      ownerNameOverride ?? inventoryItem.OwnerUser?.Name,
      inventoryItem.AssignedToUserId,
      assignedToNameOverride ?? inventoryItem.AssignedToUser?.Name,
      EnumWire.ToWire(inventoryItem.Category),
      inventoryItem.Name,
      inventoryItem.Quantity,
      inventoryItem.Unit,
      EnumWire.ToWire(inventoryItem.Status),
      inventoryItem.IsEssential,
      inventoryItem.Notes,
      inventoryItem.SortOrder,
      inventoryItem.SuggestionRuleKey,
      inventoryItem.CreatedAt,
      inventoryItem.UpdatedAt);

  public static InventoryReadinessSummaryDto CalculateReadinessSummary(IEnumerable<TripInventoryItem> inventoryItems)
  {
    var totalCount = 0;
    var packedCount = 0;
    var essentialMissingCount = 0;

    foreach (var inventoryItem in inventoryItems)
    {
      totalCount++;
      if (inventoryItem.Status is InventoryItemStatus.Packed or InventoryItemStatus.Used)
      {
        packedCount++;
      }
      if (inventoryItem.IsEssential && inventoryItem.Status is InventoryItemStatus.Needed or InventoryItemStatus.Missing)
      {
        essentialMissingCount++;
      }
    }

    var readinessPercent = totalCount == 0
      ? 0
      : (int)Math.Round(packedCount * 100.0 / totalCount, MidpointRounding.AwayFromZero);

    return new InventoryReadinessSummaryDto(totalCount, packedCount, essentialMissingCount, readinessPercent);
  }
}
