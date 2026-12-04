namespace RoadMate.Application.Inventory.DTOs.Responses;

public sealed record InventoryItemResponse(
  Guid Id,
  string Scope,
  Guid? TripId,
  Guid? GroupId,
  Guid OwnerUserId,
  string? OwnerName,
  Guid? AssignedToUserId,
  string? AssignedToName,
  string Category,
  string Name,
  int Quantity,
  string? Unit,
  string Status,
  bool IsEssential,
  string? Notes,
  int SortOrder,
  string? SuggestionRuleKey,
  DateTimeOffset CreatedAt,
  DateTimeOffset? UpdatedAt);
