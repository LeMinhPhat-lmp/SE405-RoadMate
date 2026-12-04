namespace RoadMate.Application.Inventory.DTOs.Responses;

public sealed record InventoryReadinessSummaryDto(
  int TotalCount,
  int PackedCount,
  int EssentialMissingCount,
  int ReadinessPercent);
