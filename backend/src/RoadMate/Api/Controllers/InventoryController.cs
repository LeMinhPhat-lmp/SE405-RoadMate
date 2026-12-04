using Microsoft.AspNetCore.Mvc;
using RoadMate.Application.Inventory.DTOs.Requests;
using RoadMate.Application.Inventory.Interfaces;

namespace RoadMate.Api.Controllers;

public sealed class InventoryController(
  IInventoryService inventoryService,
  IInventoryTemplateService inventoryTemplateService) : ApiControllerBase
{
  [HttpGet("trips/{tripId:guid}/inventory")]
  public async Task<IActionResult> GetTripInventory(Guid tripId, CancellationToken cancellationToken) =>
    Handle(await inventoryService.GetTripInventoryAsync(UserId, tripId, cancellationToken));

  [HttpPost("trips/{tripId:guid}/inventory")]
  public async Task<IActionResult> AddPersonalItem(Guid tripId, CreatePersonalInventoryItemRequest request, CancellationToken cancellationToken) =>
    HandleCreated(await inventoryService.AddPersonalItemAsync(UserId, tripId, request, cancellationToken));

  [HttpPost("trips/{tripId:guid}/inventory/bulk")]
  public async Task<IActionResult> BulkAddTripItems(Guid tripId, BulkAddInventoryItemsRequest request, CancellationToken cancellationToken) =>
    Handle(await inventoryService.BulkAddTripItemsAsync(UserId, tripId, request, cancellationToken));

  [HttpGet("groups/{groupId:guid}/inventory")]
  public async Task<IActionResult> GetGroupInventory(
    Guid groupId,
    [FromQuery] Guid? assignedTo,
    [FromQuery] string? status,
    [FromQuery] string? category,
    CancellationToken cancellationToken) =>
    Handle(await inventoryService.GetGroupInventoryAsync(UserId, groupId, assignedTo, status, category, cancellationToken));

  [HttpPost("groups/{groupId:guid}/inventory")]
  public async Task<IActionResult> AddSharedItem(Guid groupId, CreateSharedInventoryItemRequest request, CancellationToken cancellationToken) =>
    HandleCreated(await inventoryService.AddSharedItemAsync(UserId, groupId, request, cancellationToken));

  [HttpPatch("inventory/{itemId:guid}")]
  public async Task<IActionResult> UpdateItem(Guid itemId, UpdateInventoryItemRequest request, CancellationToken cancellationToken) =>
    Handle(await inventoryService.UpdateItemAsync(UserId, itemId, request, cancellationToken));

  [HttpPost("inventory/{itemId:guid}/claim")]
  public async Task<IActionResult> ClaimItem(Guid itemId, CancellationToken cancellationToken) =>
    Handle(await inventoryService.ClaimItemAsync(UserId, itemId, cancellationToken));

  [HttpDelete("inventory/{itemId:guid}")]
  public async Task<IActionResult> DeleteItem(Guid itemId, CancellationToken cancellationToken) =>
    Handle(await inventoryService.DeleteItemAsync(UserId, itemId, cancellationToken));

  [HttpGet("inventory/templates")]
  public IActionResult ListTemplates() =>
    Ok(inventoryTemplateService.ListTemplates());

  [HttpPost("trips/{tripId:guid}/inventory/apply-template")]
  public async Task<IActionResult> ApplyTemplate(Guid tripId, ApplyInventoryTemplateRequest request, CancellationToken cancellationToken) =>
    Handle(await inventoryTemplateService.ApplyTemplateAsync(UserId, tripId, request, cancellationToken));
}
