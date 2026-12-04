namespace RoadMate.Application.Inventory.DTOs.Requests;

public sealed record CreatePersonalInventoryItemRequest(
  string Category,
  string Name,
  int Quantity = 1,
  string? Unit = null,
  bool IsEssential = false,
  string? Notes = null,
  int SortOrder = 0,
  string? SuggestionRuleKey = null);
