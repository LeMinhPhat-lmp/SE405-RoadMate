using RoadMate.Application.Abstractions.Persistence;
using RoadMate.Application.Common;
using RoadMate.Application.Inventory.DTOs.Requests;
using RoadMate.Application.Inventory.DTOs.Responses;
using RoadMate.Application.Inventory.Interfaces;
using RoadMate.Application.Inventory.Mappers;
using RoadMate.Domain.Common;
using RoadMate.Domain.Groups;
using RoadMate.Domain.Inventory;

namespace RoadMate.Application.Inventory.Implements;

public sealed class InventoryService(
  ITripInventoryRepository tripInventoryRepository,
  ITripRepository tripRepository,
  IGroupRepository groupRepository,
  IUnitOfWork unitOfWork,
  TimeProvider timeProvider,
  ILogger<InventoryService> logger) : IInventoryService
{
  public async Task<Result<TripInventoryResponse>> GetTripInventoryAsync(Guid userId, Guid tripId, CancellationToken cancellationToken = default)
  {
    var trip = await tripRepository.GetOwnedAsync(tripId, userId, cancellationToken);
    if (trip is null) return Errors.TripNotFound;

    var personalItems = await tripInventoryRepository.ListByTripAsync(tripId, cancellationToken);
    IReadOnlyList<TripInventoryItem> sharedItems = [];
    Guid? activeGroupId = null;

    if (trip.GroupId is { } attachedGroupId)
    {
      var group = await groupRepository.GetWithMembersAsync(attachedGroupId, cancellationToken);
      if (group is not null && group.IsMember(userId))
      {
        activeGroupId = attachedGroupId;
        sharedItems = await tripInventoryRepository.ListByGroupAsync(attachedGroupId, cancellationToken: cancellationToken);
      }
    }

    var summary = InventoryMappers.CalculateReadinessSummary(personalItems.Concat(sharedItems));
    return new TripInventoryResponse(
      tripId,
      activeGroupId,
      personalItems.Select(inventoryItem => inventoryItem.ToResponse()).ToList(),
      sharedItems.Select(inventoryItem => inventoryItem.ToResponse()).ToList(),
      summary);
  }

  public async Task<Result<InventoryItemResponse>> AddPersonalItemAsync(Guid userId, Guid tripId, CreatePersonalInventoryItemRequest request, CancellationToken cancellationToken = default)
  {
    var trip = await tripRepository.GetOwnedAsync(tripId, userId, cancellationToken);
    if (trip is null) return Errors.TripNotFound;
    if (!EnumWire.TryParse<InventoryCategory>(request.Category?.Trim(), out var parsedCategory)) return InventoryErrors.InvalidCategory;

    var existingCount = await tripInventoryRepository.CountByTripAsync(tripId, cancellationToken);
    if (existingCount >= TripInventoryItem.MaxActiveItemsPerContainer) return InventoryErrors.LimitReached;

    var createResult = TripInventoryItem.CreatePersonal(tripId, userId, parsedCategory, request.Name, request.Quantity, request.Unit, request.IsEssential, request.Notes, request.SortOrder, request.SuggestionRuleKey);
    if (createResult.IsFailure) return createResult.Error;

    await tripInventoryRepository.AddAsync(createResult.Value, cancellationToken);
    await unitOfWork.SaveChangesAsync(cancellationToken);
    logger.LogInformation("Đã thêm vật dụng cá nhân {ItemId} cho chuyến {TripId}", createResult.Value.Id, tripId);
    return createResult.Value.ToResponse();
  }

  public async Task<Result<BulkAddInventoryResponse>> BulkAddTripItemsAsync(Guid userId, Guid tripId, BulkAddInventoryItemsRequest request, CancellationToken cancellationToken = default)
  {
    var trip = await tripRepository.GetOwnedAsync(tripId, userId, cancellationToken);
    if (trip is null) return Errors.TripNotFound;

    var parseResult = InventoryBatchHelpers.ParseBatchEntries(request);
    if (parseResult.IsFailure) return parseResult.Error;

    var personalEntries = parseResult.Value.Where(entry => entry.Scope == InventoryScope.Personal).ToList();
    var sharedEntries = parseResult.Value.Where(entry => entry.Scope == InventoryScope.Shared).ToList();
    var newItems = new List<TripInventoryItem>();
    var totalSkippedCount = 0;

    if (personalEntries.Count > 0)
    {
      var existingTripKeys = await tripInventoryRepository.GetExistingRuleKeysForTripAsync(tripId, cancellationToken);
      var existingTripCount = await tripInventoryRepository.CountByTripAsync(tripId, cancellationToken);
      var personalBuildResult = InventoryBatchHelpers.BuildDeduplicatedItems(personalEntries, existingTripKeys, existingTripCount, entry => TripInventoryItem.CreatePersonal(tripId, userId, entry.Category, entry.Name, entry.Quantity, entry.Unit, entry.IsEssential, entry.Notes, entry.SortOrder, entry.SuggestionRuleKey));
      if (personalBuildResult.IsFailure) return personalBuildResult.Error;
      newItems.AddRange(personalBuildResult.Value.CreatedItems);
      totalSkippedCount += personalBuildResult.Value.SkippedDuplicateCount;
    }

    Group? attachedGroup = null;
    if (sharedEntries.Count > 0)
    {
      if (trip.GroupId is not { } attachedGroupId) return InventoryErrors.TripNotAttachedToGroup;
      attachedGroup = await groupRepository.GetWithMembersAsync(attachedGroupId, cancellationToken);
      if (attachedGroup is null) return GroupErrors.NotFound;
      if (!attachedGroup.IsMember(userId)) return InventoryErrors.Forbidden;

      var existingGroupKeys = await tripInventoryRepository.GetExistingRuleKeysForGroupAsync(attachedGroupId, cancellationToken);
      var existingGroupCount = await tripInventoryRepository.CountByGroupAsync(attachedGroupId, cancellationToken);
      var sharedBuildResult = InventoryBatchHelpers.BuildDeduplicatedItems(sharedEntries, existingGroupKeys, existingGroupCount, entry => TripInventoryItem.CreateShared(attachedGroupId, userId, entry.Category, entry.Name, entry.Quantity, entry.Unit, null, entry.IsEssential, entry.Notes, entry.SortOrder, entry.SuggestionRuleKey));
      if (sharedBuildResult.IsFailure) return sharedBuildResult.Error;
      newItems.AddRange(sharedBuildResult.Value.CreatedItems);
      totalSkippedCount += sharedBuildResult.Value.SkippedDuplicateCount;
    }

    if (newItems.Count > 0)
    {
      await tripInventoryRepository.AddRangeAsync(newItems, cancellationToken);
      try { await unitOfWork.SaveChangesAsync(cancellationToken); }
      catch (UniqueViolationException) { unitOfWork.DiscardChanges(); return Error.Conflict("INVENTORY_DUPLICATE_RULE", "Vật dụng từ mẫu này đã được thêm đồng thời, hãy tải lại danh sách."); }
    }

    var ownerName = attachedGroup?.MemberOf(userId)?.User?.Name;
    var addedResponses = newItems.Select(item => item.ToResponse(item.Scope == InventoryScope.Shared ? ownerName : null)).ToList();
    return new BulkAddInventoryResponse(addedResponses.Count, totalSkippedCount, addedResponses);
  }

  public async Task<Result<GroupInventoryResponse>> GetGroupInventoryAsync(Guid userId, Guid groupId, Guid? assignedToUserId, string? status, string? category, CancellationToken cancellationToken = default)
  {
    InventoryItemStatus? parsedStatus = null;
    if (!string.IsNullOrWhiteSpace(status))
    {
      if (!EnumWire.TryParse<InventoryItemStatus>(status.Trim(), out var statusValue)) return InventoryErrors.InvalidStatus;
      parsedStatus = statusValue;
    }
    InventoryCategory? parsedCategory = null;
    if (!string.IsNullOrWhiteSpace(category))
    {
      if (!EnumWire.TryParse<InventoryCategory>(category.Trim(), out var categoryValue)) return InventoryErrors.InvalidCategory;
      parsedCategory = categoryValue;
    }

    var group = await groupRepository.GetWithMembersAsync(groupId, cancellationToken);
    if (group is null) return GroupErrors.NotFound;
    if (!group.IsMember(userId)) return InventoryErrors.Forbidden;

    var sharedItems = await tripInventoryRepository.ListByGroupAsync(groupId, assignedToUserId, parsedStatus, parsedCategory, cancellationToken);
    return new GroupInventoryResponse(groupId, sharedItems.Select(item => item.ToResponse()).ToList(), InventoryMappers.CalculateReadinessSummary(sharedItems));
  }

  public async Task<Result<InventoryItemResponse>> AddSharedItemAsync(Guid userId, Guid groupId, CreateSharedInventoryItemRequest request, CancellationToken cancellationToken = default)
  {
    var group = await groupRepository.GetWithMembersAsync(groupId, cancellationToken);
    if (group is null) return GroupErrors.NotFound;
    if (!group.IsMember(userId)) return InventoryErrors.Forbidden;
    if (!EnumWire.TryParse<InventoryCategory>(request.Category?.Trim(), out var parsedCategory)) return InventoryErrors.InvalidCategory;
    if (request.AssignedToUserId is { } assigneeId)
    {
      if (group.LeaderId != userId) return InventoryErrors.Forbidden;
      if (!group.IsMember(assigneeId)) return InventoryErrors.AssigneeNotInGroup;
    }

    var existingCount = await tripInventoryRepository.CountByGroupAsync(groupId, cancellationToken);
    if (existingCount >= TripInventoryItem.MaxActiveItemsPerContainer) return InventoryErrors.LimitReached;

    var createResult = TripInventoryItem.CreateShared(groupId, userId, parsedCategory, request.Name, request.Quantity, request.Unit, request.AssignedToUserId, request.IsEssential, request.Notes, request.SortOrder, request.SuggestionRuleKey);
    if (createResult.IsFailure) return createResult.Error;

    await tripInventoryRepository.AddAsync(createResult.Value, cancellationToken);
    await unitOfWork.SaveChangesAsync(cancellationToken);
    return createResult.Value.ToResponse(group.MemberOf(userId)?.User?.Name, request.AssignedToUserId is { } targetUserId ? group.MemberOf(targetUserId)?.User?.Name : null);
  }

  public async Task<Result<InventoryItemResponse>> UpdateItemAsync(Guid userId, Guid itemId, UpdateInventoryItemRequest request, CancellationToken cancellationToken = default)
  {
    var inventoryItem = await tripInventoryRepository.GetByIdAsync(itemId, shouldTrackChanges: true, cancellationToken);
    if (inventoryItem is null) return InventoryErrors.NotFound;

    InventoryCategory? parsedCategory = null;
    if (request.Category is not null)
    {
      if (!EnumWire.TryParse<InventoryCategory>(request.Category.Trim(), out var categoryValue)) return InventoryErrors.InvalidCategory;
      parsedCategory = categoryValue;
    }
    InventoryItemStatus? parsedStatus = null;
    if (request.Status is not null)
    {
      if (!EnumWire.TryParse<InventoryItemStatus>(request.Status.Trim(), out var statusValue)) return InventoryErrors.InvalidStatus;
      parsedStatus = statusValue;
    }

    Group? sharedGroup = null;
    var shouldUpdateAssignee = false;
    Guid? newAssigneeId = null;

    if (inventoryItem.Scope == InventoryScope.Personal)
    {
      var trip = await tripRepository.GetByIdAsync(inventoryItem.TripId!.Value, shouldTrackChanges: false, cancellationToken);
      if (trip is null) return InventoryErrors.NotFound;
      if (trip.OwnerId != userId) return InventoryErrors.Forbidden;
      if (request.AssignedToUserId.HasValue || request.ClearAssignee) return InventoryErrors.CannotAssignPersonalItem;
    }
    else
    {
      sharedGroup = await groupRepository.GetWithMembersAsync(inventoryItem.GroupId!.Value, cancellationToken);
      if (sharedGroup is null) return InventoryErrors.NotFound;
      var authorizationResult = InventoryBatchHelpers.AuthorizeSharedUpdate(inventoryItem, sharedGroup, userId, request);
      if (authorizationResult.IsFailure) return authorizationResult.Error;
      (shouldUpdateAssignee, newAssigneeId) = authorizationResult.Value;
    }

    var updateResult = inventoryItem.UpdateDetails(parsedCategory, request.Name, request.Quantity, request.Unit, parsedStatus, request.IsEssential, request.Notes, request.SortOrder, newAssigneeId, shouldUpdateAssignee, timeProvider.GetUtcNow());
    if (updateResult.IsFailure) return updateResult.Error;

    try { await unitOfWork.SaveChangesAsync(cancellationToken); }
    catch (ConcurrencyConflictException) { unitOfWork.DiscardChanges(); return OptimisticRetry.Conflict; }

    return inventoryItem.ToResponse(sharedGroup?.MemberOf(inventoryItem.OwnerUserId)?.User?.Name, inventoryItem.AssignedToUserId is { } finalAssigneeId ? sharedGroup?.MemberOf(finalAssigneeId)?.User?.Name : null);
  }

  public async Task<Result<InventoryItemResponse>> ClaimItemAsync(Guid userId, Guid itemId, CancellationToken cancellationToken = default)
  {
    var inventoryItem = await tripInventoryRepository.GetByIdAsync(itemId, shouldTrackChanges: true, cancellationToken);
    if (inventoryItem is null) return InventoryErrors.NotFound;
    if (inventoryItem.Scope != InventoryScope.Shared || inventoryItem.GroupId is not { } groupId) return InventoryErrors.CannotAssignPersonalItem;

    var group = await groupRepository.GetWithMembersAsync(groupId, cancellationToken);
    if (group is null) return InventoryErrors.NotFound;
    if (!group.IsMember(userId)) return InventoryErrors.Forbidden;

    var claimResult = inventoryItem.Claim(userId);
    if (claimResult.IsFailure) return claimResult.Error;
    inventoryItem.Touch(timeProvider.GetUtcNow());

    try { await unitOfWork.SaveChangesAsync(cancellationToken); }
    catch (ConcurrencyConflictException)
    {
      unitOfWork.DiscardChanges();
      var latestItem = await tripInventoryRepository.GetByIdAsync(itemId, shouldTrackChanges: false, cancellationToken);
      if (latestItem is null) return InventoryErrors.NotFound;
      return latestItem.AssignedToUserId.HasValue ? InventoryErrors.AlreadyAssigned : OptimisticRetry.Conflict;
    }

    return inventoryItem.ToResponse(group.MemberOf(inventoryItem.OwnerUserId)?.User?.Name, group.MemberOf(userId)?.User?.Name);
  }

  public async Task<Result> DeleteItemAsync(Guid userId, Guid itemId, CancellationToken cancellationToken = default)
  {
    var inventoryItem = await tripInventoryRepository.GetByIdAsync(itemId, shouldTrackChanges: true, cancellationToken);
    if (inventoryItem is null) return InventoryErrors.NotFound;

    if (inventoryItem.Scope == InventoryScope.Personal)
    {
      var trip = await tripRepository.GetByIdAsync(inventoryItem.TripId!.Value, shouldTrackChanges: false, cancellationToken);
      if (trip is null) return InventoryErrors.NotFound;
      if (trip.OwnerId != userId) return InventoryErrors.Forbidden;
    }
    else
    {
      var group = await groupRepository.GetWithMembersAsync(inventoryItem.GroupId!.Value, cancellationToken);
      if (group is null) return InventoryErrors.NotFound;
      if (!group.IsMember(userId) || (group.LeaderId != userId && inventoryItem.OwnerUserId != userId)) return InventoryErrors.Forbidden;
    }

    tripInventoryRepository.Delete(inventoryItem);
    await unitOfWork.SaveChangesAsync(cancellationToken);
    return Result.Success();
  }
}
