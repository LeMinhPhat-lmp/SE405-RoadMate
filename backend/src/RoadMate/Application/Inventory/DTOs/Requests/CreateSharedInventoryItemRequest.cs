namespace RoadMate.Application.Inventory.DTOs.Requests;

public sealed record CreateSharedInventoryItemRequest(
  string Category,
  string Name,
  int Quantity = 1,
  string? Unit = null,
  Guid? AssignedToUserId = null,
  bool IsEssential = false,
  string? Notes = null,
  int SortOrder = 0,
  string? SuggestionRuleKey = null);
