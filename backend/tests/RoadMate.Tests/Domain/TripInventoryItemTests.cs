using System;
using RoadMate.Domain.Inventory;
using RoadMate.Tests.TestKit;

namespace RoadMate.Tests.Domain;

public class TripInventoryItemTests
{
  [Fact]
  public void CreatePersonal_and_CreateShared_enforce_scope_invariants_and_field_limits()
  {
    var tripId = Guid.NewGuid();
    var groupId = Guid.NewGuid();
    var userId = Guid.NewGuid();

    var personal = TripInventoryItem.CreatePersonal(
      tripId,
      userId,
      InventoryCategory.Documents,
      "  GPLX & Đăng ký xe  ",
      quantity: 1,
      unit: " bộ ",
      isEssential: true,
      notes: " Để trong túi chống nước ",
      sortOrder: 2,
      suggestionRuleKey: " base_license ").ThrowIfFailed().Value;

    Assert.Equal(InventoryScope.Personal, personal.Scope);
    Assert.Equal(tripId, personal.TripId);
    Assert.Null(personal.GroupId);
    Assert.Null(personal.AssignedToUserId);
    Assert.Equal("GPLX & Đăng ký xe", personal.Name);
    Assert.Equal("bộ", personal.Unit);
    Assert.Equal("Để trong túi chống nước", personal.Notes);
    Assert.Equal("base_license", personal.SuggestionRuleKey);
    Assert.Equal(InventoryItemStatus.Needed, personal.Status);

    var assigneeId = Guid.NewGuid();
    var shared = TripInventoryItem.CreateShared(
      groupId,
      userId,
      InventoryCategory.BikeTools,
      "Bộ vá lốp",
      quantity: 2,
      unit: "bộ",
      assignedToUserId: assigneeId,
      isEssential: true).ThrowIfFailed().Value;

    Assert.Equal(InventoryScope.Shared, shared.Scope);
    Assert.Null(shared.TripId);
    Assert.Equal(groupId, shared.GroupId);
    Assert.Equal(assigneeId, shared.AssignedToUserId);

    TripInventoryItem.CreatePersonal(tripId, userId, InventoryCategory.Other, "   ").ShouldFailWith("INVALID_INVENTORY_ITEM_NAME");
    TripInventoryItem.CreatePersonal(tripId, userId, InventoryCategory.Other, new string('a', 121)).ShouldFailWith("INVALID_INVENTORY_ITEM_NAME");
    TripInventoryItem.CreatePersonal(tripId, userId, InventoryCategory.Other, "Áo mưa", quantity: 0).ShouldFailWith("INVALID_INVENTORY_QUANTITY");
    TripInventoryItem.CreatePersonal(tripId, userId, InventoryCategory.Other, "Áo mưa", quantity: 1000).ShouldFailWith("INVALID_INVENTORY_QUANTITY");
    TripInventoryItem.CreatePersonal(tripId, userId, InventoryCategory.Other, "Áo mưa", unit: new string('u', 31)).ShouldFailWith("INVENTORY_UNIT_TOO_LONG");
    TripInventoryItem.CreatePersonal(tripId, userId, InventoryCategory.Other, "Áo mưa", notes: new string('n', 501)).ShouldFailWith("INVENTORY_NOTES_TOO_LONG");
    TripInventoryItem.CreatePersonal(tripId, userId, InventoryCategory.Other, "Áo mưa", suggestionRuleKey: new string('k', 65)).ShouldFailWith("SUGGESTION_RULE_KEY_TOO_LONG");
  }

  [Fact]
  public void Claim_and_UnassignOnMemberRemoved_enforce_assignment_and_status_rules()
  {
    var groupId = Guid.NewGuid();
    var creatorId = Guid.NewGuid();
    var claimerId = Guid.NewGuid();
    var secondClaimerId = Guid.NewGuid();

    var personal = TripInventoryItem.CreatePersonal(Guid.NewGuid(), creatorId, InventoryCategory.Clothing, "Mũ bảo hiểm").ThrowIfFailed().Value;
    personal.Claim(claimerId).ShouldFailWith("CANNOT_ASSIGN_PERSONAL_ITEM");

    var shared = TripInventoryItem.CreateShared(groupId, creatorId, InventoryCategory.Medical, "Bộ sơ cứu", isEssential: true).ThrowIfFailed().Value;
    shared.Claim(claimerId).ThrowIfFailed();
    Assert.Equal(claimerId, shared.AssignedToUserId);

    shared.Claim(secondClaimerId).ShouldFailWith("INVENTORY_ITEM_ALREADY_ASSIGNED");

    shared.UpdateDetails(null, null, null, null, InventoryItemStatus.Packed, null, null, null, null, false, Make.Now).ThrowIfFailed();
    Assert.Equal(InventoryItemStatus.Packed, shared.Status);

    shared.UnassignOnMemberRemoved();
    Assert.Null(shared.AssignedToUserId);
    Assert.Equal(InventoryItemStatus.Needed, shared.Status);
  }
}
