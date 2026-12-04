namespace RoadMate.Application.Inventory.DTOs.Requests;

public sealed record UpdateInventoryItemRequest(
  string? Category = null,
  string? Name = null,
  int? Quantity = null,
  string? Unit = null,
  string? Status = null,
  bool? IsEssential = null,
  string? Notes = null,
  int? SortOrder = null,
  Guid? AssignedToUserId = null,
  bool ClearAssignee = false);
