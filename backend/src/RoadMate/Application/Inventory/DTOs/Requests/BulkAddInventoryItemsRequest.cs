namespace RoadMate.Application.Inventory.DTOs.Requests;

public sealed record BulkAddInventoryItemEntryRequest(
  string Category,
  string Name,
  int Quantity = 1,
  string? Unit = null,
  bool IsEssential = false,
  string? Notes = null,
  int SortOrder = 0,
  string? SuggestionRuleKey = null,
  string? Scope = null);

public sealed record BulkAddInventoryItemsRequest(
  IReadOnlyList<BulkAddInventoryItemEntryRequest> Items,
  string? Scope = null);
