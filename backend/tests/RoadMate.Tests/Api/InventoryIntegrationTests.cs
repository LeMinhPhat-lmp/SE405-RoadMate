using System;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.Http.Json;
using System.Text.Json;
using System.Threading.Tasks;

namespace RoadMate.Tests.Api;

[Collection("api"), Trait("Category", "Integration")]
public class InventoryIntegrationTests(ApiFixture fixture)
{
  private static string NewUid() => "it-inv-" + Guid.NewGuid().ToString("N")[..8];

  private static async Task<JsonElement> ReadJsonAsync(HttpResponseMessage response) =>
    JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement;

  private async Task<HttpClient> SyncedClientAsync(string name)
  {
    var client = fixture.ClientFor(NewUid());
    var syncResponse = await client.PostAsJsonAsync("/api/v1/auth/sync", new { name, fcmToken = (string?)null });
    Assert.Equal(HttpStatusCode.OK, syncResponse.StatusCode);
    return client;
  }

  private async Task<Guid> CreateTripAsync(HttpClient client, string title = "Cung Đà Lạt")
  {
    var tripResponse = await client.PostAsJsonAsync("/api/v1/trips", new
    {
      title,
      origin = new { name = "Sài Gòn", lat = 10.7769, lng = 106.7009 },
      destination = new { name = "Đà Lạt", lat = 11.9404, lng = 108.4583 },
      distanceKm = 300.0,
      etaMinutes = 420
    });
    Assert.Equal(HttpStatusCode.Created, tripResponse.StatusCode);
    return (await ReadJsonAsync(tripResponse)).GetProperty("id").GetGuid();
  }

  [Fact]
  public async Task Full_inventory_lifecycle_templates_claim_filters_and_member_removal_unassign_end_to_end()
  {
    var leader = await SyncedClientAsync("Trưởng đoàn Hùng");
    var member = await SyncedClientAsync("Thành viên Lan");
    var outsider = await SyncedClientAsync("Người ngoài");

    var leaderTripId = await CreateTripAsync(leader, "Chuyến trưởng đoàn");

    // 1. Templates list
    var templatesResponse = await leader.GetAsync("/api/v1/inventory/templates");
    Assert.Equal(HttpStatusCode.OK, templatesResponse.StatusCode);
    var templatesJson = await ReadJsonAsync(templatesResponse);
    Assert.Equal(4, templatesJson.GetArrayLength());

    // 2. Apply template to personal trip inventory + deduplication on second bulk call
    var applyResponse = await leader.PostAsJsonAsync($"/api/v1/trips/{leaderTripId}/inventory/apply-template", new
    {
      templateKey = "day_ride",
      scope = "personal"
    });
    Assert.Equal(HttpStatusCode.OK, applyResponse.StatusCode);
    var applyJson = await ReadJsonAsync(applyResponse);
    Assert.Equal(6, applyJson.GetProperty("addedCount").GetInt32());

    var missingTemplateResponse = await leader.PostAsJsonAsync($"/api/v1/trips/{leaderTripId}/inventory/apply-template", new
    {
      templateKey = "unknown_template"
    });
    Assert.Equal(HttpStatusCode.NotFound, missingTemplateResponse.StatusCode);

    // Add single personal item & bulk deduplication
    var addPersonalResponse = await leader.PostAsJsonAsync($"/api/v1/trips/{leaderTripId}/inventory", new
    {
      category = "other",
      name = "Khăn đa năng",
      quantity = 1,
      isEssential = false
    });
    Assert.Equal(HttpStatusCode.Created, addPersonalResponse.StatusCode);
    var personalItemId = (await ReadJsonAsync(addPersonalResponse)).GetProperty("id").GetGuid();

    var bulkResponse = await leader.PostAsJsonAsync($"/api/v1/trips/{leaderTripId}/inventory/bulk", new
    {
      items = new[]
      {
        new { category = "clothing", name = "Mũ trùng", quantity = 1, suggestionRuleKey = "base_helmet" },
        new { category = "electronics", name = "Đèn pin", quantity = 1, suggestionRuleKey = "torch_1" }
      }
    });
    Assert.Equal(HttpStatusCode.OK, bulkResponse.StatusCode);
    var bulkJson = await ReadJsonAsync(bulkResponse);
    Assert.Equal(1, bulkJson.GetProperty("addedCount").GetInt32());
    Assert.Equal(1, bulkJson.GetProperty("skippedDuplicateCount").GetInt32());

    // 3. Create group, member joins, attach leader's trip to group
    var createGroupResponse = await leader.PostAsJsonAsync("/api/v1/groups", new { name = "Đoàn Kiểm Thử Gear" });
    Assert.Equal(HttpStatusCode.Created, createGroupResponse.StatusCode);
    var groupJson = await ReadJsonAsync(createGroupResponse);
    var groupId = groupJson.GetProperty("id").GetGuid();
    var inviteCode = groupJson.GetProperty("code").GetString()!;

    var joinResponse = await member.PostAsJsonAsync("/api/v1/groups/join", new { code = inviteCode });
    Assert.Equal(HttpStatusCode.OK, joinResponse.StatusCode);

    var attachResponse = await leader.PutAsJsonAsync($"/api/v1/trips/{leaderTripId}/group", new { groupId });
    Assert.Equal(HttpStatusCode.NoContent, attachResponse.StatusCode);

    // 4. Add shared gear (unassigned) -> member claims -> member packs -> outsider rejected
    var addSharedResponse = await leader.PostAsJsonAsync($"/api/v1/groups/{groupId}/inventory", new
    {
      category = "bike_tools",
      name = "Bơm lốp mini",
      quantity = 1,
      unit = "cái",
      isEssential = true
    });
    Assert.Equal(HttpStatusCode.Created, addSharedResponse.StatusCode);
    var sharedItemId = (await ReadJsonAsync(addSharedResponse)).GetProperty("id").GetGuid();

    Assert.Equal(HttpStatusCode.Forbidden, (await outsider.PostAsync($"/api/v1/inventory/{sharedItemId}/claim", null)).StatusCode);
    var claimResponse = await member.PostAsync($"/api/v1/inventory/{sharedItemId}/claim", null);
    Assert.Equal(HttpStatusCode.OK, claimResponse.StatusCode);
    Assert.Equal(HttpStatusCode.Conflict, (await leader.PostAsync($"/api/v1/inventory/{sharedItemId}/claim", null)).StatusCode);

    var packResponse = await member.PatchAsJsonAsync($"/api/v1/inventory/{sharedItemId}", new { status = "packed" });
    Assert.Equal(HttpStatusCode.OK, packResponse.StatusCode);
    Assert.Equal("packed", (await ReadJsonAsync(packResponse)).GetProperty("status").GetString());

    // Member cannot reassign or delete leader's item
    Assert.Equal(HttpStatusCode.Forbidden, (await member.DeleteAsync($"/api/v1/inventory/{sharedItemId}")).StatusCode);

    // Group inventory filter + Trip inventory combined view
    var groupFiltered = await leader.GetAsync($"/api/v1/groups/{groupId}/inventory?status=packed&category=bike_tools");
    Assert.Equal(HttpStatusCode.OK, groupFiltered.StatusCode);
    var groupFilteredJson = await ReadJsonAsync(groupFiltered);
    Assert.Single(groupFilteredJson.GetProperty("items").EnumerateArray());
    Assert.Equal(100, groupFilteredJson.GetProperty("summary").GetProperty("readinessPercent").GetInt32());

    var tripInventoryResponse = await leader.GetAsync($"/api/v1/trips/{leaderTripId}/inventory");
    Assert.Equal(HttpStatusCode.OK, tripInventoryResponse.StatusCode);
    var tripInventoryJson = await ReadJsonAsync(tripInventoryResponse);
    Assert.Equal(8, tripInventoryJson.GetProperty("personalItems").GetArrayLength());
    Assert.Single(tripInventoryJson.GetProperty("sharedItems").EnumerateArray());
    Assert.Equal(9, tripInventoryJson.GetProperty("summary").GetProperty("totalCount").GetInt32());

    // 5. Member leaves group -> shared item unassigned & status reset to needed in DB
    var leaveResponse = await member.PostAsync($"/api/v1/groups/{groupId}/leave", null);
    Assert.Equal(HttpStatusCode.NoContent, leaveResponse.StatusCode);

    var groupAfterLeave = await ReadJsonAsync(await leader.GetAsync($"/api/v1/groups/{groupId}/inventory"));
    var unassignedItem = groupAfterLeave.GetProperty("items").EnumerateArray().Single(item => item.GetProperty("id").GetGuid() == sharedItemId);
    Assert.Equal(JsonValueKind.Null, unassignedItem.GetProperty("assignedToUserId").ValueKind);
    Assert.Equal("needed", unassignedItem.GetProperty("status").GetString());

    // 6. Soft-delete personal item
    var deleteResponse = await leader.DeleteAsync($"/api/v1/inventory/{personalItemId}");
    Assert.Equal(HttpStatusCode.NoContent, deleteResponse.StatusCode);

    var tripInventoryAfterDelete = await ReadJsonAsync(await leader.GetAsync($"/api/v1/trips/{leaderTripId}/inventory"));
    Assert.Equal(7, tripInventoryAfterDelete.GetProperty("personalItems").GetArrayLength());
  }
}
