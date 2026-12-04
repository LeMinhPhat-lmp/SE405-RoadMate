using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using RoadMate.Application.Common;
using RoadMate.Application.Groups.Interfaces;
using RoadMate.Application.Inventory.DTOs.Requests;
using RoadMate.Application.Inventory.Interfaces;
using RoadMate.Application.Inventory.Validators;
using RoadMate.Domain.Groups;
using RoadMate.Domain.Inventory;
using RoadMate.Tests.TestKit;

namespace RoadMate.Tests.Application;

public class InventoryServiceTests
{
  [Fact]
  public async Task Personal_and_shared_authorization_matrix_is_enforced()
  {
    var world = new World();
    var leader = world.AddUser("Trưởng đoàn Minh");
    var memberA = world.AddUser("Thành viên An");
    var memberB = world.AddUser("Thành viên Bình");
    var outsider = world.AddUser("Người ngoài");

    var group = Make.Group(leader.Id, "Đoàn Bảo Lộc");
    group.Join(memberA.Id, world.Clock.Now).ThrowIfFailed();
    group.Join(memberB.Id, world.Clock.Now).ThrowIfFailed();
    world.Groups.Add(group);

    var leaderTrip = Make.DraftTrip(leader.Id);
    leaderTrip.AttachGroup(group.Id).ThrowIfFailed();
    var memberATrip = Make.DraftTrip(memberA.Id);
    memberATrip.AttachGroup(group.Id).ThrowIfFailed();
    world.Trips.AddRange([leaderTrip, memberATrip]);

    var inventoryService = world.Get<IInventoryService>();

    // Personal item: only trip owner can read/add/update/delete
    var personalItem = (await inventoryService.AddPersonalItemAsync(
      memberA.Id,
      memberATrip.Id,
      new CreatePersonalInventoryItemRequest("documents", "GPLX A2", 1, "bộ", true),
      default)).ThrowIfFailed().Value;

    (await inventoryService.GetTripInventoryAsync(outsider.Id, memberATrip.Id, default)).ShouldFailWith("TRIP_NOT_FOUND");
    (await inventoryService.AddPersonalItemAsync(outsider.Id, memberATrip.Id, new CreatePersonalInventoryItemRequest("other", "Nước", 1), default)).ShouldFailWith("TRIP_NOT_FOUND");
    (await inventoryService.UpdateItemAsync(outsider.Id, personalItem.Id, new UpdateInventoryItemRequest(Status: "packed"), default)).ShouldFailWith("INVENTORY_FORBIDDEN");
    (await inventoryService.UpdateItemAsync(leader.Id, personalItem.Id, new UpdateInventoryItemRequest(Status: "packed"), default)).ShouldFailWith("INVENTORY_FORBIDDEN");
    (await inventoryService.DeleteItemAsync(leader.Id, personalItem.Id, default)).ShouldFailWith("INVENTORY_FORBIDDEN");

    // Shared item: outsider blocked; invalid assignee rejected; memberA creates unassigned shared item
    (await inventoryService.GetGroupInventoryAsync(outsider.Id, group.Id, null, null, null, default)).ShouldFailWith("INVENTORY_FORBIDDEN");
    (await inventoryService.AddSharedItemAsync(outsider.Id, group.Id, new CreateSharedInventoryItemRequest("bike_tools", "Bơm"), default)).ShouldFailWith("INVENTORY_FORBIDDEN");
    (await inventoryService.AddSharedItemAsync(leader.Id, group.Id, new CreateSharedInventoryItemRequest("bike_tools", "Bơm", AssignedToUserId: outsider.Id), default)).ShouldFailWith("ASSIGNEE_NOT_IN_GROUP");

    var sharedItem = (await inventoryService.AddSharedItemAsync(
      memberA.Id,
      group.Id,
      new CreateSharedInventoryItemRequest("bike_tools", "Bộ vá lốp", 1, "bộ", AssignedToUserId: null, IsEssential: true),
      default)).ThrowIfFailed().Value;

    // Claim: outsider blocked; memberB claims; second claim gets 409 INVENTORY_ITEM_ALREADY_ASSIGNED
    (await inventoryService.ClaimItemAsync(outsider.Id, sharedItem.Id, default)).ShouldFailWith("INVENTORY_FORBIDDEN");
    var claimed = (await inventoryService.ClaimItemAsync(memberB.Id, sharedItem.Id, default)).ThrowIfFailed().Value;
    Assert.Equal(memberB.Id, claimed.AssignedToUserId);
    (await inventoryService.ClaimItemAsync(memberA.Id, sharedItem.Id, default)).ShouldFailWith("INVENTORY_ITEM_ALREADY_ASSIGNED");

    // Assignee (memberB, not creator/leader) can toggle status, cannot edit details, cannot reassign
    var statusUpdated = (await inventoryService.UpdateItemAsync(memberB.Id, sharedItem.Id, new UpdateInventoryItemRequest(Status: "packed"), default)).ThrowIfFailed().Value;
    Assert.Equal("packed", statusUpdated.Status);
    (await inventoryService.UpdateItemAsync(memberB.Id, sharedItem.Id, new UpdateInventoryItemRequest(Name: "Tên khác"), default)).ShouldFailWith("INVENTORY_FORBIDDEN");
    (await inventoryService.UpdateItemAsync(memberB.Id, sharedItem.Id, new UpdateInventoryItemRequest(AssignedToUserId: memberA.Id), default)).ShouldFailWith("INVENTORY_FORBIDDEN");

    // Creator (memberA, not leader) can edit details, cannot reassign or assign to non-member
    var detailsUpdated = (await inventoryService.UpdateItemAsync(memberA.Id, sharedItem.Id, new UpdateInventoryItemRequest(Quantity: 2, Notes: "Kèm keo"), default)).ThrowIfFailed().Value;
    Assert.Equal(2, detailsUpdated.Quantity);
    (await inventoryService.UpdateItemAsync(memberA.Id, sharedItem.Id, new UpdateInventoryItemRequest(AssignedToUserId: memberA.Id), default)).ShouldFailWith("INVENTORY_FORBIDDEN");

    // Leader can reassign to another active member (memberA) or unassign, and validates active membership
    (await inventoryService.UpdateItemAsync(leader.Id, sharedItem.Id, new UpdateInventoryItemRequest(AssignedToUserId: outsider.Id), default)).ShouldFailWith("ASSIGNEE_NOT_IN_GROUP");
    var reassigned = (await inventoryService.UpdateItemAsync(leader.Id, sharedItem.Id, new UpdateInventoryItemRequest(AssignedToUserId: memberA.Id), default)).ThrowIfFailed().Value;
    Assert.Equal(memberA.Id, reassigned.AssignedToUserId);

    // Delete: memberB (neither creator nor leader) cannot delete; creator or leader can delete
    (await inventoryService.DeleteItemAsync(memberB.Id, sharedItem.Id, default)).ShouldFailWith("INVENTORY_FORBIDDEN");
    (await inventoryService.DeleteItemAsync(memberA.Id, sharedItem.Id, default)).ThrowIfFailed();
    (await inventoryService.GetGroupInventoryAsync(leader.Id, group.Id, null, null, null, default)).ThrowIfFailed().Value.Items.ShouldBeEmpty();
  }

  [Fact]
  public async Task MemberRemovedFromGroup_unassigns_shared_gear_resets_status_and_notifies_leader()
  {
    var world = new World();
    var leader = world.AddUser("Leader", fcm: "fcm-leader");
    var memberLeaving = world.AddUser("Leaving Member", fcm: "fcm-leaving");
    var memberKicked = world.AddUser("Kicked Member", fcm: "fcm-kicked");

    var group = Make.Group(leader.Id, "Đoàn Hà Giang");
    group.Join(memberLeaving.Id, world.Clock.Now).ThrowIfFailed();
    group.Join(memberKicked.Id, world.Clock.Now).ThrowIfFailed();
    world.Groups.Add(group);

    var memberLeavingTrip = Make.DraftTrip(memberLeaving.Id);
    memberLeavingTrip.AttachGroup(group.Id).ThrowIfFailed();
    world.Trips.Add(memberLeavingTrip);

    var inventoryService = world.Get<IInventoryService>();
    var groupService = world.Get<IGroupService>();

    var leavingItem = (await inventoryService.AddSharedItemAsync(
      leader.Id,
      group.Id,
      new CreateSharedInventoryItemRequest("bike_tools", "Bơm lốp", AssignedToUserId: memberLeaving.Id),
      default)).ThrowIfFailed().Value;
    await inventoryService.UpdateItemAsync(memberLeaving.Id, leavingItem.Id, new UpdateInventoryItemRequest(Status: "packed"), default);

    var kickedItem = (await inventoryService.AddSharedItemAsync(
      leader.Id,
      group.Id,
      new CreateSharedInventoryItemRequest("medical", "Bộ sơ cứu", AssignedToUserId: memberKicked.Id),
      default)).ThrowIfFailed().Value;
    await inventoryService.UpdateItemAsync(memberKicked.Id, kickedItem.Id, new UpdateInventoryItemRequest(Status: "used"), default);

    var leaderItem = (await inventoryService.AddSharedItemAsync(
      leader.Id,
      group.Id,
      new CreateSharedInventoryItemRequest("electronics", "Bộ đàm", AssignedToUserId: leader.Id),
      default)).ThrowIfFailed().Value;
    await inventoryService.UpdateItemAsync(leader.Id, leaderItem.Id, new UpdateInventoryItemRequest(Status: "packed"), default);

    // 1. Member leaves group -> their assigned item unassigned & status reset to needed; leader notified
    (await groupService.LeaveAsync(memberLeaving.Id, group.Id, default)).ThrowIfFailed();

    var afterLeave = (await inventoryService.GetGroupInventoryAsync(leader.Id, group.Id, null, null, null, default)).ThrowIfFailed().Value;
    var updatedLeavingItem = afterLeave.Items.Single(item => item.Id == leavingItem.Id);
    Assert.Null(updatedLeavingItem.AssignedToUserId);
    Assert.Equal("needed", updatedLeavingItem.Status);

    // Leader's own item untouched
    Assert.Equal(leader.Id, afterLeave.Items.Single(item => item.Id == leaderItem.Id).AssignedToUserId);
    Assert.Equal("packed", afterLeave.Items.Single(item => item.Id == leaderItem.Id).Status);

    // Leaving member's trip no longer sees shared items on GetTripInventoryAsync
    var leavingTripInventory = (await inventoryService.GetTripInventoryAsync(memberLeaving.Id, memberLeavingTrip.Id, default)).ThrowIfFailed().Value;
    Assert.Null(leavingTripInventory.GroupId);
    Assert.Empty(leavingTripInventory.SharedItems);

    Assert.Single(world.Push.Calls);
    Assert.Contains(leader.Id, world.Push.Calls[0].Users);
    Assert.Equal("inventory_unassigned", world.Push.Calls[0].Content.Data["type"]);

    // 2. Leader kicks memberKicked -> kickedItem unassigned & reset to needed; leader notified again
    (await groupService.RemoveMemberAsync(leader.Id, group.Id, memberKicked.Id, default)).ThrowIfFailed();

    var afterKick = (await inventoryService.GetGroupInventoryAsync(leader.Id, group.Id, null, null, null, default)).ThrowIfFailed().Value;
    var updatedKickedItem = afterKick.Items.Single(item => item.Id == kickedItem.Id);
    Assert.Null(updatedKickedItem.AssignedToUserId);
    Assert.Equal("needed", updatedKickedItem.Status);
    Assert.Equal(2, world.Push.Calls.Count);

    // 3. Last member (leader) leaves -> group closes; item unassigned and NO push notification sent
    (await groupService.LeaveAsync(leader.Id, group.Id, default)).ThrowIfFailed();
    Assert.Equal(GroupStatus.Closed, group.Status);
    Assert.Null(world.InventoryItems.Single(item => item.Id == leaderItem.Id).AssignedToUserId);
    Assert.Equal(InventoryItemStatus.Needed, world.InventoryItems.Single(item => item.Id == leaderItem.Id).Status);
    Assert.Equal(2, world.Push.Calls.Count);
  }

  [Fact]
  public async Task Bulk_insert_deduplicates_against_db_and_within_batch_and_calculates_readiness_summary()
  {
    var world = new World();
    var rider = world.AddUser("Rider");
    var trip = Make.DraftTrip(rider.Id);
    world.Trips.Add(trip);

    var inventoryService = world.Get<IInventoryService>();
    var templateService = world.Get<IInventoryTemplateService>();

    Assert.Equal(["day_ride", "mountain_pass", "rainy_season", "multi_day_camping"], templateService.ListTemplates().Select(template => template.Key));
    (await templateService.ApplyTemplateAsync(rider.Id, trip.Id, new ApplyInventoryTemplateRequest("non_existent_key"), default)).ShouldFailWith("TEMPLATE_NOT_FOUND");

    // Apply day_ride template (6 items)
    var firstApply = (await templateService.ApplyTemplateAsync(rider.Id, trip.Id, new ApplyInventoryTemplateRequest("day_ride", "personal"), default)).ThrowIfFailed().Value;
    Assert.Equal(6, firstApply.AddedCount);
    Assert.Equal(0, firstApply.SkippedDuplicateCount);

    // Bulk add with: 1 existing key (base_helmet), 2 identical intra-batch keys (custom_lock), 1 unique key, 2 items with null key
    var bulkResult = (await inventoryService.BulkAddTripItemsAsync(
      rider.Id,
      trip.Id,
      new BulkAddInventoryItemsRequest(
      [
        new BulkAddInventoryItemEntryRequest("clothing", "Mũ bảo hiểm trùng", 1, SuggestionRuleKey: "BASE_HELMET"),
        new BulkAddInventoryItemEntryRequest("bike_tools", "Khoá đĩa 1", 1, IsEssential: true, SuggestionRuleKey: "custom_lock"),
        new BulkAddInventoryItemEntryRequest("bike_tools", "Khoá đĩa 2", 1, IsEssential: true, SuggestionRuleKey: "custom_lock"),
        new BulkAddInventoryItemEntryRequest("electronics", "Camera hành trình", 1, IsEssential: false, SuggestionRuleKey: "action_cam"),
        new BulkAddInventoryItemEntryRequest("other", "Khăn giấy", 2, IsEssential: false, SuggestionRuleKey: null),
        new BulkAddInventoryItemEntryRequest("other", "Túi nilon", 3, IsEssential: false, SuggestionRuleKey: "   ")
      ]),
      default)).ThrowIfFailed().Value;

    Assert.Equal(4, bulkResult.AddedCount);
    Assert.Equal(2, bulkResult.SkippedDuplicateCount);

    // Mark some items packed/used/missing to verify readiness summary
    var tripInventory = (await inventoryService.GetTripInventoryAsync(rider.Id, trip.Id, default)).ThrowIfFailed().Value;
    Assert.Equal(10, tripInventory.PersonalItems.Count);
    Assert.Equal(0, tripInventory.Summary.ReadinessPercent);

    // day_ride has 5 essential items + custom_lock (essential) = 6 essential items total
    Assert.Equal(6, tripInventory.Summary.EssentialMissingCount);

    var essentialItems = tripInventory.PersonalItems.Where(item => item.IsEssential).Take(3).ToList();
    await inventoryService.UpdateItemAsync(rider.Id, essentialItems[0].Id, new UpdateInventoryItemRequest(Status: "packed"), default);
    await inventoryService.UpdateItemAsync(rider.Id, essentialItems[1].Id, new UpdateInventoryItemRequest(Status: "used"), default);
    await inventoryService.UpdateItemAsync(rider.Id, essentialItems[2].Id, new UpdateInventoryItemRequest(Status: "missing"), default);

    var updatedInventory = (await inventoryService.GetTripInventoryAsync(rider.Id, trip.Id, default)).ThrowIfFailed().Value;
    Assert.Equal(10, updatedInventory.Summary.TotalCount);
    Assert.Equal(2, updatedInventory.Summary.PackedCount);
    Assert.Equal(4, updatedInventory.Summary.EssentialMissingCount); // 6 essential - 2 packed/used (1 missing still counts!) = 4
    Assert.Equal(20, updatedInventory.Summary.ReadinessPercent);
  }

  [Fact]
  public async Task Enforces_150_item_cap_after_deduplication_and_maps_concurrency_conflict_to_409()
  {
    var world = new World();
    var rider = world.AddUser("Rider");
    var trip = Make.DraftTrip(rider.Id);
    world.Trips.Add(trip);

    for (var itemIndex = 0; itemIndex < 148; itemIndex++)
    {
      var seededItem = TripInventoryItem.CreatePersonal(
        trip.Id,
        rider.Id,
        InventoryCategory.Other,
        $"Item {itemIndex}",
        suggestionRuleKey: $"existing_key_{itemIndex}").ThrowIfFailed().Value;
      world.InventoryItems.Add(seededItem);
    }

    var inventoryService = world.Get<IInventoryService>();

    // Adding 3 net-new items exceeds 150 (148 + 3 = 151) -> 409 INVENTORY_LIMIT_REACHED
    (await inventoryService.BulkAddTripItemsAsync(
      rider.Id,
      trip.Id,
      new BulkAddInventoryItemsRequest(
      [
        new BulkAddInventoryItemEntryRequest("other", "New 1", SuggestionRuleKey: "new_1"),
        new BulkAddInventoryItemEntryRequest("other", "New 2", SuggestionRuleKey: "new_2"),
        new BulkAddInventoryItemEntryRequest("other", "New 3", SuggestionRuleKey: "new_3")
      ]),
      default)).ShouldFailWith("INVENTORY_LIMIT_REACHED");

    // Batch of 4 items where 2 are duplicates -> netNew = 2, 148 + 2 = 150 -> succeeds!
    var capFillResult = (await inventoryService.BulkAddTripItemsAsync(
      rider.Id,
      trip.Id,
      new BulkAddInventoryItemsRequest(
      [
        new BulkAddInventoryItemEntryRequest("other", "Dup 0", SuggestionRuleKey: "existing_key_0"),
        new BulkAddInventoryItemEntryRequest("other", "Dup 1", SuggestionRuleKey: "existing_key_1"),
        new BulkAddInventoryItemEntryRequest("other", "New A", SuggestionRuleKey: "new_a"),
        new BulkAddInventoryItemEntryRequest("other", "New B", SuggestionRuleKey: "new_b")
      ]),
      default)).ThrowIfFailed().Value;
    Assert.Equal(2, capFillResult.AddedCount);
    Assert.Equal(2, capFillResult.SkippedDuplicateCount);

    // Item #151 fails
    (await inventoryService.AddPersonalItemAsync(
      rider.Id,
      trip.Id,
      new CreatePersonalInventoryItemRequest("other", "Item 151"),
      default)).ShouldFailWith("INVENTORY_LIMIT_REACHED");

    // Soft-deleting 1 item frees up a slot
    var targetItemId = capFillResult.AddedItems[0].Id;
    (await inventoryService.DeleteItemAsync(rider.Id, targetItemId, default)).ThrowIfFailed();
    (await inventoryService.AddPersonalItemAsync(
      rider.Id,
      trip.Id,
      new CreatePersonalInventoryItemRequest("other", "Replacement Item"),
      default)).ThrowIfFailed();

    // ConcurrencyConflictException on UpdateItemAsync maps cleanly to 409 CONCURRENCY_CONFLICT
    var replacementId = world.InventoryItems.First(item => item.Name == "Replacement Item").Id;
    world.OnBeforeSave = () => throw new ConcurrencyConflictException(new InvalidOperationException("simulated xmin conflict"));
    (await inventoryService.UpdateItemAsync(rider.Id, replacementId, new UpdateInventoryItemRequest(Status: "packed"), default))
      .ShouldFailWith("CONCURRENCY_CONFLICT");
  }

  [Fact]
  public void Validators_reject_invalid_inventory_requests()
  {
    var personalValidator = new CreatePersonalInventoryItemRequestValidator();
    personalValidator.Validate(new CreatePersonalInventoryItemRequest("invalid_cat", "Mũ")).ShouldFailWith("INVALID_INVENTORY_CATEGORY");
    personalValidator.Validate(new CreatePersonalInventoryItemRequest("clothing", "   ")).ShouldFailWith("INVALID_INVENTORY_ITEM_NAME");
    personalValidator.Validate(new CreatePersonalInventoryItemRequest("clothing", "Mũ", Quantity: 0)).ShouldFailWith("INVALID_INVENTORY_QUANTITY");
    personalValidator.Validate(new CreatePersonalInventoryItemRequest("clothing", "Mũ", Unit: new string('x', 31))).ShouldFailWith("INVENTORY_UNIT_TOO_LONG");
    personalValidator.Validate(new CreatePersonalInventoryItemRequest("clothing", "Mũ", Notes: new string('x', 501))).ShouldFailWith("INVENTORY_NOTES_TOO_LONG");
    Assert.True(personalValidator.Validate(new CreatePersonalInventoryItemRequest("clothing", "Mũ bảo hiểm", 1, "cái", true)).IsValid);

    var updateValidator = new UpdateInventoryItemRequestValidator();
    updateValidator.Validate(new UpdateInventoryItemRequest(Status: "broken")).ShouldFailWith("INVALID_INVENTORY_STATUS");
    updateValidator.Validate(new UpdateInventoryItemRequest(Category: "unknown")).ShouldFailWith("INVALID_INVENTORY_CATEGORY");
    Assert.True(updateValidator.Validate(new UpdateInventoryItemRequest(Status: "packed")).IsValid);

    var bulkValidator = new BulkAddInventoryItemsRequestValidator();
    bulkValidator.Validate(new BulkAddInventoryItemsRequest([])).ShouldFailWith("INVALID_INVENTORY_BATCH");
    bulkValidator.Validate(new BulkAddInventoryItemsRequest([new BulkAddInventoryItemEntryRequest("clothing", "Mũ")], Scope: "invalid")).ShouldFailWith("INVALID_INVENTORY_SCOPE");
  }
}

file static class InventoryTestAssertions
{
  public static void ShouldBeEmpty<T>(this IReadOnlyCollection<T> collection) => Assert.Empty(collection);
}
