using RoadMate.Application.Inventory.DTOs.Requests;
using RoadMate.Application.Inventory.DTOs.Responses;
using RoadMate.Domain.Common;

namespace RoadMate.Application.Inventory.Interfaces;

public interface IInventoryTemplateService
{
  IReadOnlyList<InventoryTemplateDto> ListTemplates();
  Task<Result<BulkAddInventoryResponse>> ApplyTemplateAsync(Guid userId, Guid tripId, ApplyInventoryTemplateRequest request, CancellationToken cancellationToken = default);
}
