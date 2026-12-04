namespace RoadMate.Application.Inventory.DTOs.Responses;

public sealed record BulkAddInventoryResponse(
  int AddedCount,
  int SkippedDuplicateCount,
  IReadOnlyList<InventoryItemResponse> AddedItems);
