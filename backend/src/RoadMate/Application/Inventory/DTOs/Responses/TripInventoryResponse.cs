namespace RoadMate.Application.Inventory.DTOs.Responses;

public sealed record TripInventoryResponse(
  Guid TripId,
  Guid? GroupId,
  IReadOnlyList<InventoryItemResponse> PersonalItems,
  IReadOnlyList<InventoryItemResponse> SharedItems,
  InventoryReadinessSummaryDto Summary);
