using RoadMate.Application.Inventory.DTOs.Requests;
using RoadMate.Application.Inventory.DTOs.Responses;
using RoadMate.Domain.Common;

namespace RoadMate.Application.Inventory.Interfaces;

public interface IInventoryService
{
  Task<Result<TripInventoryResponse>> GetTripInventoryAsync(Guid userId, Guid tripId, CancellationToken cancellationToken = default);
  Task<Result<InventoryItemResponse>> AddPersonalItemAsync(Guid userId, Guid tripId, CreatePersonalInventoryItemRequest request, CancellationToken cancellationToken = default);
  Task<Result<BulkAddInventoryResponse>> BulkAddTripItemsAsync(Guid userId, Guid tripId, BulkAddInventoryItemsRequest request, CancellationToken cancellationToken = default);
  Task<Result<GroupInventoryResponse>> GetGroupInventoryAsync(Guid userId, Guid groupId, Guid? assignedToUserId, string? status, string? category, CancellationToken cancellationToken = default);
  Task<Result<InventoryItemResponse>> AddSharedItemAsync(Guid userId, Guid groupId, CreateSharedInventoryItemRequest request, CancellationToken cancellationToken = default);
  Task<Result<InventoryItemResponse>> UpdateItemAsync(Guid userId, Guid itemId, UpdateInventoryItemRequest request, CancellationToken cancellationToken = default);
  Task<Result<InventoryItemResponse>> ClaimItemAsync(Guid userId, Guid itemId, CancellationToken cancellationToken = default);
  Task<Result> DeleteItemAsync(Guid userId, Guid itemId, CancellationToken cancellationToken = default);
}
