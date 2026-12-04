using RoadMate.Application.Inventory.DTOs.Requests;
using RoadMate.Application.Inventory.DTOs.Responses;
using RoadMate.Application.Inventory.Interfaces;
using RoadMate.Domain.Common;
using RoadMate.Domain.Inventory;

namespace RoadMate.Application.Inventory.Implements;

public sealed class InventoryTemplateService(IInventoryService inventoryService) : IInventoryTemplateService
{
  public IReadOnlyList<InventoryTemplateDto> ListTemplates() => InventoryTemplates.All;

  public Task<Result<BulkAddInventoryResponse>> ApplyTemplateAsync(
    Guid userId,
    Guid tripId,
    ApplyInventoryTemplateRequest request,
    CancellationToken cancellationToken = default)
  {
    var template = InventoryTemplates.FindByKey(request.TemplateKey);
    if (template is null)
    {
      return Task.FromResult<Result<BulkAddInventoryResponse>>(InventoryErrors.TemplateNotFound);
    }

    var targetScope = string.IsNullOrWhiteSpace(request.Scope) ? "personal" : request.Scope.Trim();
    if (!EnumWire.TryParse<InventoryScope>(targetScope, out _))
    {
      return Task.FromResult<Result<BulkAddInventoryResponse>>(InventoryErrors.InvalidScope);
    }

    var bulkItems = template.Items
      .Select(templateItem => new BulkAddInventoryItemEntryRequest(
        templateItem.Category,
        templateItem.Name,
        templateItem.Quantity,
        templateItem.Unit,
        templateItem.IsEssential,
        templateItem.Notes,
        templateItem.SortOrder,
        templateItem.SuggestionRuleKey,
        targetScope))
      .ToList();

    return inventoryService.BulkAddTripItemsAsync(
      userId,
      tripId,
      new BulkAddInventoryItemsRequest(bulkItems, targetScope),
      cancellationToken);
  }
}
