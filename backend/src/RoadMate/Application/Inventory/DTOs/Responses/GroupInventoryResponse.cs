namespace RoadMate.Application.Inventory.DTOs.Responses;

public sealed record GroupInventoryResponse(
  Guid GroupId,
  IReadOnlyList<InventoryItemResponse> Items,
  InventoryReadinessSummaryDto Summary);
