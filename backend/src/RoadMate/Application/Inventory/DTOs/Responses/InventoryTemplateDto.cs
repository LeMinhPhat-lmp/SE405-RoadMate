namespace RoadMate.Application.Inventory.DTOs.Responses;

public sealed record InventoryTemplateItemDto(
  string SuggestionRuleKey,
  string Category,
  string Name,
  int Quantity,
  string? Unit,
  bool IsEssential,
  string? Notes,
  int SortOrder);

public sealed record InventoryTemplateDto(
  string Key,
  string Name,
  string Description,
  IReadOnlyList<InventoryTemplateItemDto> Items);
