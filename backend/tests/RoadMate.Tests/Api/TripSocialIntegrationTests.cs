using System;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.Http.Json;
using System.Text.Json;
using System.Threading.Tasks;
using Microsoft.Extensions.DependencyInjection;
using RoadMate.Domain.Trips;
using RoadMate.Application.Abstractions.Persistence;
using RoadMate.Infrastructure.Persistence.Repositories;
using RoadMate.Tests.TestKit;
using RoadMate.Infrastructure.Persistence;

namespace RoadMate.Tests.Api;

[Collection("api"), Trait("Category", "Integration")]
public class TripSocialIntegrationTests(ApiFixture fixture)
{
  private static string NewUid() => "it-ts-" + Guid.NewGuid().ToString("N")[..8];

  private static async Task<JsonElement> ReadJsonAsync(HttpResponseMessage response) =>
    JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement;

  private async Task<(HttpClient Client, Guid UserId)> SyncedClientAsync(string name, string? phone = null)
  {
    var client = fixture.ClientFor(NewUid(), phone);
    var syncResponse = await client.PostAsJsonAsync("/api/v1/auth/sync", new { name, fcmToken = (string?)null });
    Assert.Equal(HttpStatusCode.OK, syncResponse.StatusCode);
    var userId = (await ReadJsonAsync(syncResponse)).GetProperty("id").GetGuid();
    return (client, userId);
  }

  private static async Task<Guid> CreateTripAsync(HttpClient client, string title, bool liveShare = true)
  {
    var response = await client.PostAsJsonAsync("/api/v1/trips", new
    {
      title,
      origin = new { name = "Sài Gòn", lat = 10.7769, lng = 106.7009 },
      destination = new { name = "Đà Lạt", lat = 11.9404, lng = 108.4583 },
      waypoints = new[] { new { name = "Bảo Lộc", lat = 11.5479, lng = 107.8077, plannedStayMin = 15 } },
      plannedPolyline = "encoded_poly_route",
      distanceKm = 310.0,
      etaMinutes = 420,
      avoidHighway = false,
      avoidToll = true,
      liveShare
    });
    Assert.Equal(HttpStatusCode.Created, response.StatusCode);
    return (await ReadJsonAsync(response)).GetProperty("id").GetGuid();
  }

  [Fact]
  public async Task Avatar_changes_are_visible_on_the_public_profile_and_can_be_cleared()
  {
    var (owner, id) = await SyncedClientAsync("Mai");
    var (viewer, _) = await SyncedClientAsync("Minh");
    const string url = "https://example.test/photos/mai.png?alt=media&token=example";
    var profile = $"/api/v1/users/{id}";

    var saved = await owner.PutAsJsonAsync("/api/v1/me", new { avatarUrl = url });
    saved.EnsureSuccessStatusCode();
    Assert.Equal(url, (await owner.GetFromJsonAsync<JsonElement>("/api/v1/me")).GetProperty("avatarUrl").GetString());
    Assert.Equal(url, (await viewer.GetFromJsonAsync<JsonElement>(profile)).GetProperty("avatarUrl").GetString());

    var cleared = await owner.PutAsJsonAsync("/api/v1/me", new { avatarUrl = "" });
    cleared.EnsureSuccessStatusCode();
    var current = await viewer.GetFromJsonAsync<JsonElement>(profile);
    Assert.Equal("Mai", current.GetProperty("name").GetString());
    Assert.True(!current.TryGetProperty("avatarUrl", out var avatar) || avatar.ValueKind == JsonValueKind.Null);
  }

  [Fact]
  public async Task Finished_only_publishing_public_feed_privacy_and_clone_work_end_to_end()
  {
    var (owner, _) = await SyncedClientAsync("Anh Hùng", phone: "0988222333");
    await owner.PutAsJsonAsync("/api/v1/users/me", new
    {
      bloodType = "A+",
      medicalNotes = "Private allergy",
      vehicleType = "Yamaha Tracer 9",
      plateNumber = "59A1-55555"
    });
    await owner.PostAsJsonAsync("/api/v1/emergency-contacts", new { name = "Mẹ", phone = "0909111222" });

    var tripId = await CreateTripAsync(owner, "Cung Đà Lạt Thực Tế");

    // Draft cannot be published
    var draftPublish = await owner.PutAsJsonAsync($"/api/v1/trips/{tripId}/visibility", new { visibility = "public" });
    Assert.Equal(HttpStatusCode.Conflict, draftPublish.StatusCode);
    Assert.Equal("TRIP_NOT_FINISHED", (await ReadJsonAsync(draftPublish)).GetProperty("code").GetString());

    // Start -> Active cannot be published
    var startResponse = await owner.PostAsJsonAsync($"/api/v1/trips/{tripId}/start", new { });
    Assert.Equal(HttpStatusCode.OK, startResponse.StatusCode);
    var activePublish = await owner.PutAsJsonAsync($"/api/v1/trips/{tripId}/visibility", new { visibility = "public" });
    Assert.Equal(HttpStatusCode.Conflict, activePublish.StatusCode);
    Assert.Equal("TRIP_CANNOT_PUBLISH_ACTIVE", (await ReadJsonAsync(activePublish)).GetProperty("code").GetString());

    // Finish -> Public succeeds
    var finishResponse = await owner.PostAsJsonAsync($"/api/v1/trips/{tripId}/finish", new { });
    Assert.Equal(HttpStatusCode.OK, finishResponse.StatusCode);

    var publishResponse = await owner.PutAsJsonAsync($"/api/v1/trips/{tripId}/visibility", new
    {
      visibility = "public",
      shareCaption = "Đèo Bảo Lộc sương mù rất đẹp",
      tags = new[] { "Da-Lat", "Pass" }
    });
    Assert.Equal(HttpStatusCode.OK, publishResponse.StatusCode);

    var ownerTrip = await ReadJsonAsync(await owner.GetAsync($"/api/v1/trips/{tripId}"));
    Assert.Equal("public", ownerTrip.GetProperty("visibility").GetString());
    Assert.Equal("Đèo Bảo Lộc sương mù rất đẹp", ownerTrip.GetProperty("shareCaption").GetString());
    Assert.Equal("da-lat", ownerTrip.GetProperty("tags")[0].GetString());

    var (viewer, _) = await SyncedClientAsync("Khách Phượt");

    // Feed + public detail leak zero private/safety fields
    var feedResponse = await viewer.GetAsync("/api/v1/feed/trips?sort=recent&tag=da-lat");
    Assert.Equal(HttpStatusCode.OK, feedResponse.StatusCode);
    var feedRaw = await feedResponse.Content.ReadAsStringAsync();
    Assert.Contains(tripId.ToString(), feedRaw, StringComparison.OrdinalIgnoreCase);

    var detailResponse = await viewer.GetAsync($"/api/v1/public/trips/{tripId}");
    Assert.Equal(HttpStatusCode.OK, detailResponse.StatusCode);
    var detailRaw = await detailResponse.Content.ReadAsStringAsync();

    var forbiddenTokens = new[]
    {
      "trackingToken", "trackingExpiresAt", "liveShare", "recipients", "alerts",
      "lostSignalAlertOpen", "restUntil", "bloodType", "medicalNotes", "plateNumber",
      "phone", "email", "emergencyContacts", "fcmToken", "0988222333", "59A1-55555", "Private allergy"
    };
    foreach (var rawBody in new[] { feedRaw, detailRaw })
    {
      foreach (var forbiddenToken in forbiddenTokens)
      {
        Assert.DoesNotContain(forbiddenToken, rawBody, StringComparison.OrdinalIgnoreCase);
      }
    }

    // Clone creates clean draft trip and increments cloneCount
    var cloneResponse = await viewer.PostAsJsonAsync($"/api/v1/public/trips/{tripId}/clone", new { title = "Cung Đà Lạt Clone" });
    Assert.Equal(HttpStatusCode.Created, cloneResponse.StatusCode);
    var clonedJson = await ReadJsonAsync(cloneResponse);
    Assert.Equal("draft", clonedJson.GetProperty("status").GetString());
    Assert.Equal("Cung Đà Lạt Clone", clonedJson.GetProperty("title").GetString());
    Assert.False(clonedJson.GetProperty("liveShare").GetBoolean());
    Assert.Equal(JsonValueKind.Null, clonedJson.GetProperty("trackingUrl").ValueKind);
    Assert.Equal(0, clonedJson.GetProperty("alertContactIds").GetArrayLength());
    Assert.Equal(1, clonedJson.GetProperty("waypoints").GetArrayLength());

    var detailAfterClone = await ReadJsonAsync(await viewer.GetAsync($"/api/v1/public/trips/{tripId}"));
    Assert.Equal(1, detailAfterClone.GetProperty("cloneCount").GetInt32());
  }

  [Fact]
  public async Task Nearby_feed_filters_departures_and_returns_bounded_photos_in_journal_order()
  {
    var (owner, ownerId) = await SyncedClientAsync("Mai");
    var (viewer, viewerId) = await SyncedClientAsync("Minh");
    var trip = await CreateTripAsync(owner, "Album");
    (await owner.PostAsJsonAsync($"/api/v1/trips/{trip}/start", new { })).EnsureSuccessStatusCode();
    (await owner.PostAsJsonAsync($"/api/v1/trips/{trip}/finish", new { })).EnsureSuccessStatusCode();
    (await owner.PutAsJsonAsync($"/api/v1/trips/{trip}/visibility", new { visibility = "public" })).EnsureSuccessStatusCode();
    var path = $"/api/v1/feed/trips?ownerId={ownerId}";
    Assert.Equal(HttpStatusCode.BadRequest, (await viewer.GetAsync(path + "&nearLat=10")).StatusCode);
    Assert.Equal(HttpStatusCode.BadRequest, (await viewer.GetAsync(path + "&nearLat=91&nearLng=0")).StatusCode);
    var far = await viewer.GetFromJsonAsync<JsonElement>(path + "&nearLat=11.94&nearLng=108.45");
    Assert.Empty(far.GetProperty("items").EnumerateArray());
    var near = await viewer.GetFromJsonAsync<JsonElement>(path + "&sort=popular&nearLat=10.78&nearLng=106.7");
    Assert.Equal(trip, near.GetProperty("items")[0].GetProperty("id").GetGuid());
    Assert.Equal("encoded_poly_route", near.GetProperty("items")[0].GetProperty("plannedPolyline").GetString());

    using var scope = fixture.Scope();
    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
    var now = DateTimeOffset.UtcNow;
    for (int i = 6; i >= 1; i--)
    {
      var draft = new MemoryDraft(MemoryType.Photo, $"users/{ownerId}/trips/{trip}/{i}.jpg", null, null, null, null, null, null, now.AddMinutes(i));
      db.Memories.Add(Memory.Create(trip, draft, now).Value);
    }
    await db.SaveChangesAsync();
    var model = new TripFeedReadModel(db, new FakeStorage(), scope.ServiceProvider.GetRequiredService<IFollowReadModel>());
    var query = new PublicTripFeedQuery("recent", null, null, null, null, ownerId, null, null, 10);
    var card = Assert.Single((await model.ExplorePublicTripsAsync(viewerId, query)).Items);
    Assert.Equal(5, card.PhotoUrls!.Count);
    Assert.EndsWith("/1.jpg", card.CoverMediaUrl);
    Assert.EndsWith("/5.jpg", card.PhotoUrls[4]);
    Assert.Equal(card.PhotoUrls, (await model.GetPublicTripDetailAsync(trip, viewerId))!.PhotoUrls);
    var journal = await owner.GetFromJsonAsync<JsonElement>("/api/v1/trips");
    Assert.Equal("public", journal[0].GetProperty("visibility").GetString());
  }

  [Fact]
  public async Task Idempotent_likes_bookmarks_and_comments_maintain_exact_counters()
  {
    var (owner, _) = await SyncedClientAsync("Owner");
    var (viewer, _) = await SyncedClientAsync("Viewer");

    var tripId = await CreateTripAsync(owner, "Hà Giang Loop");
    Assert.Equal(HttpStatusCode.OK, (await owner.PostAsJsonAsync($"/api/v1/trips/{tripId}/start", new { })).StatusCode);
    Assert.Equal(HttpStatusCode.OK, (await owner.PostAsJsonAsync($"/api/v1/trips/{tripId}/finish", new { })).StatusCode);
    Assert.Equal(HttpStatusCode.OK, (await owner.PutAsJsonAsync($"/api/v1/trips/{tripId}/visibility", new { visibility = "public" })).StatusCode);

    // Concurrent idempotent likes from same user must count as 1
    var likeResponses = await Task.WhenAll(
      viewer.PostAsync($"/api/v1/public/trips/{tripId}/like", null),
      viewer.PostAsync($"/api/v1/public/trips/{tripId}/like", null));
    Assert.All(likeResponses, response => Assert.Equal(HttpStatusCode.OK, response.StatusCode));

    var detailLiked = await ReadJsonAsync(await viewer.GetAsync($"/api/v1/public/trips/{tripId}"));
    Assert.Equal(1, detailLiked.GetProperty("likeCount").GetInt32());
    Assert.True(detailLiked.GetProperty("isLikedByMe").GetBoolean());

    // Idempotent unlike
    Assert.Equal(HttpStatusCode.OK, (await viewer.DeleteAsync($"/api/v1/public/trips/{tripId}/like")).StatusCode);
    var secondUnlike = await viewer.DeleteAsync($"/api/v1/public/trips/{tripId}/like");
    Assert.Equal(HttpStatusCode.OK, secondUnlike.StatusCode);
    Assert.Equal(0, (await ReadJsonAsync(secondUnlike)).GetProperty("likeCount").GetInt32());

    // Bookmark + /me/bookmarks
    Assert.Equal(HttpStatusCode.OK, (await viewer.PostAsync($"/api/v1/public/trips/{tripId}/bookmark", null)).StatusCode);
    var myBookmarks = await ReadJsonAsync(await viewer.GetAsync("/api/v1/me/bookmarks"));
    Assert.Contains(myBookmarks.GetProperty("items").EnumerateArray(), item => item.GetProperty("id").GetGuid() == tripId);

    // Comments + 1-level nesting + delete
    var commentResponse = await viewer.PostAsJsonAsync($"/api/v1/public/trips/{tripId}/comments", new { content = "Quá đẹp!" });
    Assert.Equal(HttpStatusCode.Created, commentResponse.StatusCode);
    var commentId = (await ReadJsonAsync(commentResponse)).GetProperty("id").GetGuid();

    var replyResponse = await owner.PostAsJsonAsync($"/api/v1/public/trips/{tripId}/comments", new { content = "Cảm ơn bạn!", parentCommentId = commentId });
    Assert.Equal(HttpStatusCode.Created, replyResponse.StatusCode);
    var replyId = (await ReadJsonAsync(replyResponse)).GetProperty("id").GetGuid();

    var nestedReplyResponse = await viewer.PostAsJsonAsync($"/api/v1/public/trips/{tripId}/comments", new { content = "Cấp 2", parentCommentId = replyId });
    Assert.Equal(HttpStatusCode.BadRequest, nestedReplyResponse.StatusCode);
    Assert.Equal("COMMENT_NESTING_TOO_DEEP", (await ReadJsonAsync(nestedReplyResponse)).GetProperty("code").GetString());

    Assert.Equal(HttpStatusCode.NoContent, (await owner.DeleteAsync($"/api/v1/public/trips/{tripId}/comments/{replyId}")).StatusCode);
    var detailAfterDelete = await ReadJsonAsync(await viewer.GetAsync($"/api/v1/public/trips/{tripId}"));
    Assert.Equal(1, detailAfterDelete.GetProperty("commentCount").GetInt32());

    // Concurrent DELETE from comment author and trip owner must decrement commentCount only once
    var concurrentDeleteResponses = await Task.WhenAll(
      viewer.DeleteAsync($"/api/v1/public/trips/{tripId}/comments/{commentId}"),
      owner.DeleteAsync($"/api/v1/public/trips/{tripId}/comments/{commentId}"));
    Assert.All(concurrentDeleteResponses, response =>
      Assert.True(response.StatusCode is HttpStatusCode.NoContent or HttpStatusCode.NotFound));
    Assert.Contains(concurrentDeleteResponses, response => response.StatusCode == HttpStatusCode.NoContent);

    var detailAfterConcurrentDelete = await ReadJsonAsync(await viewer.GetAsync($"/api/v1/public/trips/{tripId}"));
    Assert.Equal(0, detailAfterConcurrentDelete.GetProperty("commentCount").GetInt32());
  }

  [Fact]
  public async Task Non_owner_is_blocked_from_private_trip_memories_and_media_urls()
  {
    var (owner, _) = await SyncedClientAsync("Owner");
    var (stranger, _) = await SyncedClientAsync("Stranger");

    var privateTripId = await CreateTripAsync(owner, "Chuyến riêng tư");
    Assert.Equal(HttpStatusCode.OK, (await owner.PostAsJsonAsync($"/api/v1/trips/{privateTripId}/start", new { })).StatusCode);
    Assert.Equal(HttpStatusCode.OK, (await owner.PostAsJsonAsync($"/api/v1/trips/{privateTripId}/finish", new { })).StatusCode);

    // Seed a photo memory directly into DB (no GCS configured in test container)
    var memoryId = Guid.NewGuid();
    using (var scope = fixture.Scope())
    {
      var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
      var memory = Memory.Create(
        privateTripId,
        new MemoryDraft(MemoryType.Photo, $"users/fake/trips/{privateTripId}/{Guid.NewGuid():N}.jpg", "Ảnh bí mật", null, null, null, null, null, null),
        DateTimeOffset.UtcNow).Value;
      typeof(RoadMate.Domain.Abstractions.Entity).GetProperty(nameof(RoadMate.Domain.Abstractions.Entity.Id))!.SetValue(memory, memoryId);
      dbContext.Memories.Add(memory);
      await dbContext.SaveChangesAsync();
    }

    var memoriesResponse = await stranger.GetAsync($"/api/v1/public/trips/{privateTripId}/memories");
    Assert.Equal(HttpStatusCode.NotFound, memoriesResponse.StatusCode);

    var mediaUrlResponse = await stranger.GetAsync($"/api/v1/memories/{memoryId}/media-url");
    Assert.Equal(HttpStatusCode.NotFound, mediaUrlResponse.StatusCode);
  }
}
