using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.Http.Json;
using System.Text.Json;
using System.Threading.Tasks;

namespace RoadMate.Tests.Api;

[Collection("api"), Trait("Category", "Integration")]
public class PublicGroupIntegrationTests(ApiFixture fixture)
{
  private static string NewUid() => "it-pg-" + Guid.NewGuid().ToString("N")[..8];

  private static async Task<JsonElement> ReadJsonAsync(HttpResponseMessage response) =>
    JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement;

  private async Task<HttpClient> SyncedClientAsync(string name, string? phone = null)
  {
    var client = fixture.ClientFor(NewUid(), phone);
    var syncResponse = await client.PostAsJsonAsync("/api/v1/auth/sync", new { name, fcmToken = (string?)null });
    Assert.Equal(HttpStatusCode.OK, syncResponse.StatusCode);
    return client;
  }

  [Fact]
  public async Task Public_group_discovery_filters_and_privacy_masking_work_end_to_end()
  {
    var leader = await SyncedClientAsync("Trưởng đoàn Bảo", phone: "0988111222");
    await leader.PutAsJsonAsync("/api/v1/users/me", new
    {
      bloodType = "AB+",
      medicalNotes = "Sensitive medical note",
      vehicleType = "Honda CB500X",
      plateNumber = "59A3-88888"
    });
    await leader.PostAsJsonAsync("/api/v1/emergency-contacts", new { name = "Bố", phone = "0909333444" });

    var tripResponse = await leader.PostAsJsonAsync("/api/v1/trips", new
    {
      title = "Cung Đà Lạt",
      origin = new { name = "Sài Gòn", lat = 10.7769, lng = 106.7009 },
      destination = new { name = "Đà Lạt", lat = 11.9404, lng = 108.4583 },
      plannedPolyline = "sample_poly_xyz",
      distanceKm = 305.0,
      etaMinutes = 420,
      avoidHighway = false,
      avoidToll = false,
      liveShare = true
    });
    Assert.Equal(HttpStatusCode.Created, tripResponse.StatusCode);
    var tripId = (await ReadJsonAsync(tripResponse)).GetProperty("id").GetGuid();

    var createGroupResponse = await leader.PostAsJsonAsync("/api/v1/groups", new
    {
      name = "Phượt Đà Lạt Cuối Tuần",
      meetingName = "Cổng Đầm Sen",
      meetingLat = 10.766,
      meetingLng = 106.636,
      departAt = DateTime.UtcNow.AddDays(3)
    });
    Assert.Equal(HttpStatusCode.Created, createGroupResponse.StatusCode);
    var groupJson = await ReadJsonAsync(createGroupResponse);
    var groupId = groupJson.GetProperty("id").GetGuid();
    var inviteCode = groupJson.GetProperty("code").GetString()!;

    var patchResponse = await leader.PatchAsJsonAsync($"/api/v1/groups/{groupId}/settings", new
    {
      visibility = "public",
      description = "Chạy chill ngắm cảnh đèo Bảo Lộc",
      originName = "TP.HCM",
      originLat = 10.7769,
      originLng = 106.7009,
      destName = "Đà Lạt",
      destLat = 11.9404,
      destLng = 108.4583,
      plannedTripId = tripId,
      maxMembers = 8,
      pace = "chill",
      minBikeCc = 150,
      requiresApproval = true,
      tags = new[] { "Mountain", "Camping" }
    });
    Assert.Equal(HttpStatusCode.OK, patchResponse.StatusCode);

    var viewer = await SyncedClientAsync("Khách xem");
    var browseResponse = await viewer.GetAsync("/api/v1/groups/public?q=Đà%20Lạt&pace=chill&maxBikeCc=150&tag=mountain&nearLat=10.77&nearLng=106.70&radiusKm=30");
    Assert.Equal(HttpStatusCode.OK, browseResponse.StatusCode);
    var browseRawBody = await browseResponse.Content.ReadAsStringAsync();
    var browseJson = JsonDocument.Parse(browseRawBody).RootElement;
    Assert.Contains(browseJson.GetProperty("items").EnumerateArray(), item => item.GetProperty("id").GetGuid() == groupId);

    var detailResponse = await viewer.GetAsync($"/api/v1/groups/{groupId}/public");
    Assert.Equal(HttpStatusCode.OK, detailResponse.StatusCode);
    var detailRawBody = await detailResponse.Content.ReadAsStringAsync();
    var detailJson = JsonDocument.Parse(detailRawBody).RootElement;
    Assert.Equal("none", detailJson.GetProperty("callerJoinStatus").GetString());
    Assert.Equal("sample_poly_xyz", detailJson.GetProperty("routePreview").GetProperty("plannedPolyline").GetString());

    // Privacy check: zero PII / safety / invite code fields in /public responses
    var forbiddenTokens = new[]
    {
      "trackingToken", "bloodType", "medicalNotes", "plateNumber",
      "phone", "email", "emergencyContacts", "\"code\"", "lastLat", "lastLng", "lastBattery",
      inviteCode, "0988111222", "59A3-88888", "Sensitive medical note"
    };
    foreach (var rawBody in new[] { browseRawBody, detailRawBody })
    {
      foreach (var forbiddenToken in forbiddenTokens)
      {
        Assert.DoesNotContain(forbiddenToken, rawBody, StringComparison.OrdinalIgnoreCase);
      }
    }
  }

  [Fact]
  public async Task Concurrent_approvals_racing_for_final_slot_never_oversubscribe_group()
  {
    var leader = await SyncedClientAsync("Trưởng đoàn");
    var applicantOne = await SyncedClientAsync("Ứng viên 1");
    var applicantTwo = await SyncedClientAsync("Ứng viên 2");

    var createdGroup = await ReadJsonAsync(await leader.PostAsJsonAsync("/api/v1/groups", new { name = "Nhóm 2 xe" }));
    var groupId = createdGroup.GetProperty("id").GetGuid();

    var patchResponse = await leader.PatchAsJsonAsync($"/api/v1/groups/{groupId}/settings", new
    {
      visibility = "public",
      maxMembers = 2,
      requiresApproval = true
    });
    Assert.Equal(HttpStatusCode.OK, patchResponse.StatusCode);

    var reqOneResponse = await applicantOne.PostAsJsonAsync($"/api/v1/groups/{groupId}/join-requests", new { message = "Xin vào 1", bikeSnapshot = "Winner X" });
    var reqTwoResponse = await applicantTwo.PostAsJsonAsync($"/api/v1/groups/{groupId}/join-requests", new { message = "Xin vào 2", bikeSnapshot = "Exciter 155" });
    Assert.Equal(HttpStatusCode.Created, reqOneResponse.StatusCode);
    Assert.Equal(HttpStatusCode.Created, reqTwoResponse.StatusCode);

    var reqOneId = (await ReadJsonAsync(reqOneResponse)).GetProperty("id").GetGuid();
    var reqTwoId = (await ReadJsonAsync(reqTwoResponse)).GetProperty("id").GetGuid();

    var approveResults = await Task.WhenAll(
      leader.PostAsync($"/api/v1/groups/{groupId}/join-requests/{reqOneId}/approve", null),
      leader.PostAsync($"/api/v1/groups/{groupId}/join-requests/{reqTwoId}/approve", null));

    var succeededCount = approveResults.Count(response => response.StatusCode == HttpStatusCode.OK);
    var conflictCount = approveResults.Count(response => response.StatusCode == HttpStatusCode.Conflict);
    Assert.Equal(1, succeededCount);
    Assert.Equal(1, conflictCount);

    var finalGroup = await ReadJsonAsync(await leader.GetAsync($"/api/v1/groups/{groupId}"));
    Assert.Equal(2, finalGroup.GetProperty("members").GetArrayLength());
  }
}
