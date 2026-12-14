using System;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using RoadMate.Application.Abstractions.Persistence;
using RoadMate.Application.Journal.Interfaces;
using RoadMate.Application.Social.DTOs.Requests;
using RoadMate.Application.Social.Interfaces;
using RoadMate.Domain.Trips;
using RoadMate.Domain.Users;
using RoadMate.Tests.TestKit;

namespace RoadMate.Tests.Application;

public class TripSocialServiceTests
{
  private static readonly JsonSerializerOptions WebJson = new(JsonSerializerDefaults.Web);

  private static Trip SeedFinishedTrip(
    World world,
    User owner,
    string title = "Đà Lạt 2N1Đ",
    TripVisibility visibility = TripVisibility.Public,
    double distanceKm = 300,
    string[]? tags = null,
    DateTimeOffset? publishedAt = null,
    int likeCount = 0)
  {
    var details = new TripDetails(
      title,
      "Sài Gòn",
      Make.Point(10.77, 106.70),
      "Đà Lạt",
      Make.Point(11.94, 108.45),
      "poly_123",
      distanceKm,
      420,
      false,
      true,
      world.Clock.Now.AddDays(2),
      15,
      CrashSensitivity.High,
      LiveShare: true);

    var trip = Trip.Create(owner.Id, details, [Make.Waypoint("Bảo Lộc", 10)], []).ThrowIfFailed().Value;
    trip.Start(world.Clock.Now).ThrowIfFailed();
    trip.ApplyLivePosition(Make.Point(10.8, 106.8), 40, 80, true, world.Clock.Now, world.Clock.Now);
    trip.MarkLostSignalRaised(world.Clock.Now);
    trip.Finish(world.Clock.Now.AddHours(4), TimeSpan.FromHours(2), new TripStatisticsValues(distanceKm, 300, 20, 1, 80, 50, 1500, 1)).ThrowIfFailed();

    if (visibility != TripVisibility.Private)
    {
      var tagsCsv = tags is null ? null : TripTags.Normalize(tags).Value;
      trip.UpdateVisibility(visibility, "Cung tuyệt vời", null, tagsCsv, publishedAt ?? world.Clock.Now.AddHours(5)).ThrowIfFailed();
    }

    if (likeCount > 0)
    {
      typeof(Trip).GetProperty(nameof(Trip.LikeCount))!.SetValue(trip, likeCount);
    }

    world.Trips.Add(trip);
    return trip;
  }

  [Fact]
  public async Task Public_trip_dtos_leak_zero_private_or_safety_fields()
  {
    var world = new World();
    var owner = world.AddUser("Anh Tuấn", fcm: "secret-fcm-123", phone: "0988111222");
    owner.UpdateProfile(new ProfileUpdate(
      "Anh Tuấn",
      "https://cdn.example.com/avatar.jpg",
      "O+",
      "Dị ứng thuốc kháng sinh",
      "Honda CB500X",
      "59A3-77777",
      25,
      CrashSensitivity.High,
      null,
      null,
      null)).ThrowIfFailed();
    var contact = world.AddContact(owner, "0909888777");
    var viewer = world.AddUser("Người xem");

    var trip = SeedFinishedTrip(world, owner, tags: ["pass", "dalat"]);
    trip.SetRecipients([contact.Id]);

    var feedService = world.Get<ITripFeedService>();
    var exploreResult = (await feedService.ExploreAsync(viewer.Id, new PublicTripFeedQueryRequest(), default)).ThrowIfFailed().Value;
    var detailResult = (await feedService.GetPublicDetailAsync(viewer.Id, trip.Id, default)).ThrowIfFailed().Value;

    var exploreJson = JsonSerializer.Serialize(exploreResult, WebJson);
    var detailJson = JsonSerializer.Serialize(detailResult, WebJson);

    var forbiddenKeys = new[]
    {
      "trackingToken", "trackingExpiresAt", "liveShare", "recipients", "alerts",
      "lostSignalAlertOpen", "restUntil", "\"live\"", "email", "phone",
      "bloodType", "medicalNotes", "plateNumber", "fcmToken", "emergencyContacts",
      "0988111222", "59A3-77777", "Dị ứng thuốc kháng sinh", "secret-fcm-123", trip.TrackingToken!
    };

    foreach (var json in new[] { exploreJson, detailJson })
    {
      foreach (var forbiddenKey in forbiddenKeys)
      {
        Assert.DoesNotContain(forbiddenKey, json, StringComparison.OrdinalIgnoreCase);
      }
    }
  }

  [Fact]
  public async Task Visibility_service_enforces_finished_status_and_cover_ownership()
  {
    var world = new World();
    var owner = world.AddUser("Owner");
    var other = world.AddUser("Other");
    var visibilityService = world.Get<ITripVisibilityService>();

    var draftTrip = Make.DraftTrip(owner.Id);
    var activeTrip = Make.ActiveTrip(owner.Id, now: world.Clock.Now);
    var finishedTrip = SeedFinishedTrip(world, owner, visibility: TripVisibility.Private);
    world.Trips.AddRange([draftTrip, activeTrip]);

    (await visibilityService.UpdateVisibilityAsync(owner.Id, draftTrip.Id, new UpdateTripVisibilityRequest("public"), default))
      .ShouldFailWith("TRIP_NOT_FINISHED");

    (await visibilityService.UpdateVisibilityAsync(owner.Id, activeTrip.Id, new UpdateTripVisibilityRequest("public"), default))
      .ShouldFailWith("TRIP_CANNOT_PUBLISH_ACTIVE");

    // Foreign coverMediaPath rejected
    (await visibilityService.UpdateVisibilityAsync(
      owner.Id,
      finishedTrip.Id,
      new UpdateTripVisibilityRequest("public", CoverMediaPath: $"users/{other.FirebaseUid}/trips/{finishedTrip.Id}/{Guid.NewGuid():N}.jpg"),
      default)).ShouldFailWith("INVALID_COVER_MEDIA_PATH");

    // Valid owned coverMediaPath succeeds
    var validPath = $"users/{owner.FirebaseUid}/trips/{finishedTrip.Id}/{Guid.NewGuid():N}.jpg";
    var updated = (await visibilityService.UpdateVisibilityAsync(
      owner.Id,
      finishedTrip.Id,
      new UpdateTripVisibilityRequest("public", "  Chuyến tuyệt vời ", validPath, ["Ha-Giang", "Pass"]),
      default)).ThrowIfFailed().Value;

    Assert.Equal("public", updated.Visibility);
    Assert.Equal("Chuyến tuyệt vời", updated.ShareCaption);
    Assert.Equal(validPath, updated.CoverMediaPath);
    Assert.NotNull(updated.CoverMediaUrl);
    Assert.Equal(["ha-giang", "pass"], updated.Tags);
  }

  [Fact]
  public async Task Interactions_are_idempotent_and_keep_counters_accurate()
  {
    var world = new World();
    var owner = world.AddUser("Owner");
    var viewer = world.AddUser("Viewer");
    var trip = SeedFinishedTrip(world, owner);
    var interactionService = world.Get<ITripInteractionService>();

    var like1 = (await interactionService.LikeAsync(viewer.Id, trip.Id, default)).ThrowIfFailed().Value;
    var like2 = (await interactionService.LikeAsync(viewer.Id, trip.Id, default)).ThrowIfFailed().Value;
    Assert.True(like1.Liked);
    Assert.Equal(1, like1.LikeCount);
    Assert.Equal(1, like2.LikeCount);

    var unlike1 = (await interactionService.UnlikeAsync(viewer.Id, trip.Id, default)).ThrowIfFailed().Value;
    var unlike2 = (await interactionService.UnlikeAsync(viewer.Id, trip.Id, default)).ThrowIfFailed().Value;
    Assert.False(unlike1.Liked);
    Assert.Equal(0, unlike1.LikeCount);
    Assert.Equal(0, unlike2.LikeCount);

    var bm1 = (await interactionService.BookmarkAsync(viewer.Id, trip.Id, default)).ThrowIfFailed().Value;
    var bm2 = (await interactionService.BookmarkAsync(viewer.Id, trip.Id, default)).ThrowIfFailed().Value;
    Assert.True(bm1.Bookmarked);
    Assert.Equal(1, bm1.BookmarkCount);
    Assert.Equal(1, bm2.BookmarkCount);

    var unbm1 = (await interactionService.UnbookmarkAsync(viewer.Id, trip.Id, default)).ThrowIfFailed().Value;
    Assert.False(unbm1.Bookmarked);
    Assert.Equal(0, unbm1.BookmarkCount);
  }

  [Fact]
  public async Task Comments_enforce_one_level_nesting_push_notifications_and_delete_authorization()
  {
    var world = new World();
    var owner = world.AddUser("Chủ chuyến", fcm: "fcm-owner");
    var commenter = world.AddUser("Người bình luận", fcm: "fcm-commenter");
    var replier = world.AddUser("Người trả lời", fcm: "fcm-replier");
    var stranger = world.AddUser("Người lạ");
    var trip = SeedFinishedTrip(world, owner);
    var commentService = world.Get<ITripCommentService>();

    var topComment = (await commentService.AddCommentAsync(commenter.Id, trip.Id, new CreateTripCommentRequest("Cung đẹp!"), default)).ThrowIfFailed().Value;
    Assert.Equal(1, trip.CommentCount);
    Assert.Contains(world.Push.Calls, call => call.Users.Contains(owner.Id) && call.Content.Data["type"] == "trip_comment");

    world.Clock.Advance(TimeSpan.FromMinutes(1));
    var replyComment = (await commentService.AddCommentAsync(replier.Id, trip.Id, new CreateTripCommentRequest("Chuẩn luôn", topComment.Id), default)).ThrowIfFailed().Value;
    Assert.Equal(2, trip.CommentCount);
    Assert.Contains(world.Push.Calls, call => call.Users.Contains(commenter.Id) && call.Content.Data["type"] == "trip_comment_reply");

    // 2nd level reply rejected
    (await commentService.AddCommentAsync(owner.Id, trip.Id, new CreateTripCommentRequest("Reply cấp 2", replyComment.Id), default))
      .ShouldFailWith("COMMENT_NESTING_TOO_DEEP");

    // Cross-trip parent comment rejected
    var otherTrip = SeedFinishedTrip(world, owner, "Chuyến khác");
    (await commentService.AddCommentAsync(commenter.Id, otherTrip.Id, new CreateTripCommentRequest("Sai chuyến", topComment.Id), default))
      .ShouldFailWith("COMMENT_NOT_FOUND");

    // Stranger cannot delete
    (await commentService.DeleteCommentAsync(stranger.Id, trip.Id, topComment.Id, default))
      .ShouldFailWith("FORBIDDEN_COMMENT_DELETE");

    // Author or owner can delete and decrements CommentCount
    (await commentService.DeleteCommentAsync(owner.Id, trip.Id, replyComment.Id, default)).ThrowIfFailed();
    Assert.Equal(1, trip.CommentCount);
  }

  [Fact]
  public async Task Concurrent_or_repeated_comment_delete_only_decrements_comment_count_once()
  {
    var world = new World();
    var owner = world.AddUser("Chủ chuyến");
    var commenter = world.AddUser("Người bình luận");
    var trip = SeedFinishedTrip(world, owner);
    var commentService = world.Get<ITripCommentService>();
    var commentRepository = world.Get<ITripCommentRepository>();

    var firstComment = (await commentService.AddCommentAsync(commenter.Id, trip.Id, new CreateTripCommentRequest("Bình luận 1"), default)).ThrowIfFailed().Value;
    var secondComment = (await commentService.AddCommentAsync(commenter.Id, trip.Id, new CreateTripCommentRequest("Bình luận 2"), default)).ThrowIfFailed().Value;
    Assert.Equal(2, trip.CommentCount);

    // Concurrent delete by author and trip owner racing on the same comment
    var concurrentResults = await Task.WhenAll(
      commentService.DeleteCommentAsync(commenter.Id, trip.Id, firstComment.Id, default),
      commentService.DeleteCommentAsync(owner.Id, trip.Id, firstComment.Id, default));
    Assert.Contains(concurrentResults, result => result.IsSuccess);
    Assert.Equal(1, trip.CommentCount);

    // Repeated delete on already deleted comment must not decrement again
    (await commentService.DeleteCommentAsync(owner.Id, trip.Id, firstComment.Id, default)).ShouldFailWith("COMMENT_NOT_FOUND");
    Assert.Equal(1, trip.CommentCount);

    // Atomic conditional soft-delete returns deleted count (>0) only once for active comment
    Assert.Equal(1, await commentRepository.SoftDeleteIfActiveAsync(secondComment.Id, trip.Id, commenter.Id, world.Clock.Now, default));
    Assert.Equal(0, await commentRepository.SoftDeleteIfActiveAsync(secondComment.Id, trip.Id, owner.Id, world.Clock.Now, default));
  }

  [Fact]
  public async Task Private_trip_memories_and_media_urls_are_blocked_for_non_owners()
  {
    var world = new World();
    var owner = world.AddUser("Owner");
    var stranger = world.AddUser("Stranger");
    var privateTrip = SeedFinishedTrip(world, owner, visibility: TripVisibility.Private);
    var followersTrip = SeedFinishedTrip(world, owner, visibility: TripVisibility.Followers);
    var publicTrip = SeedFinishedTrip(world, owner, visibility: TripVisibility.Public);

    var privateMediaPath = $"users/{owner.FirebaseUid}/trips/{privateTrip.Id}/{Guid.NewGuid():N}.jpg";
    var publicMediaPath = $"users/{owner.FirebaseUid}/trips/{publicTrip.Id}/{Guid.NewGuid():N}.jpg";

    var privateMemory = Memory.Create(privateTrip.Id, new MemoryDraft(MemoryType.Photo, privateMediaPath, "riêng tư", null, null, null, null, null, null), world.Clock.Now).ThrowIfFailed().Value;
    var publicMemory = Memory.Create(publicTrip.Id, new MemoryDraft(MemoryType.Photo, publicMediaPath, "công khai", null, null, null, null, null, null), world.Clock.Now).ThrowIfFailed().Value;
    world.Memories.AddRange([privateMemory, publicMemory]);

    var feedService = world.Get<ITripFeedService>();
    var mediaService = world.Get<IMediaService>();

    // Non-owner blocked from private and followers-only trips
    (await feedService.ListMemoriesAsync(stranger.Id, privateTrip.Id, null, null, default)).ShouldFailWith("TRIP_NOT_VISIBLE");
    (await feedService.ListMemoriesAsync(stranger.Id, followersTrip.Id, null, null, default)).ShouldFailWith("TRIP_NOT_VISIBLE");
    (await mediaService.GetDownloadUrlAsync(stranger.Id, privateMemory.Id, default)).ShouldFailWith("MEMORY_NOT_FOUND");

    // Owner and public viewer succeed
    (await mediaService.GetDownloadUrlAsync(owner.Id, privateMemory.Id, default)).ThrowIfFailed();
    var publicMemories = (await feedService.ListMemoriesAsync(stranger.Id, publicTrip.Id, null, null, default)).ThrowIfFailed().Value;
    Assert.Single(publicMemories.Items);
    (await mediaService.GetDownloadUrlAsync(stranger.Id, publicMemory.Id, default)).ThrowIfFailed();
  }

  [Fact]
  public async Task Clone_feed_sorting_and_bookmarks_filtering_work_end_to_end()
  {
    var world = new World();
    var owner = world.AddUser("Owner");
    var viewer = world.AddUser("Viewer");

    var tripOldPopular = SeedFinishedTrip(world, owner, "Hà Giang", distanceKm: 400, tags: ["pass"], publishedAt: world.Clock.Now, likeCount: 10);
    var tripNewest = SeedFinishedTrip(world, owner, "Mộc Châu", distanceKm: 200, tags: ["tea"], publishedAt: world.Clock.Now.AddHours(2), likeCount: 2);
    var tripDeleted = SeedFinishedTrip(world, owner, "Đã xoá", distanceKm: 150, publishedAt: world.Clock.Now.AddHours(3), likeCount: 50);

    var feedService = world.Get<ITripFeedService>();
    var interactionService = world.Get<ITripInteractionService>();
    var cloneService = world.Get<ITripCloneService>();

    // Popular sort puts tripDeleted first before soft-delete, then tripOldPopular after soft-delete
    (await interactionService.BookmarkAsync(viewer.Id, tripOldPopular.Id, default)).ThrowIfFailed();
    (await interactionService.BookmarkAsync(viewer.Id, tripDeleted.Id, default)).ThrowIfFailed();
    tripDeleted.SoftDelete(owner.Id, world.Clock.Now.AddHours(4));

    var popularPage = (await feedService.ExploreAsync(viewer.Id, new PublicTripFeedQueryRequest { Sort = "popular", Limit = 1 }, default)).ThrowIfFailed().Value;
    Assert.Single(popularPage.Items);
    Assert.Equal(tripOldPopular.Id, popularPage.Items[0].Id);
    Assert.True(popularPage.HasMore);

    var popularPage2 = (await feedService.ExploreAsync(viewer.Id, new PublicTripFeedQueryRequest { Sort = "popular", Cursor = popularPage.NextCursor, Limit = 1 }, default)).ThrowIfFailed().Value;
    Assert.Single(popularPage2.Items);
    Assert.Equal(tripNewest.Id, popularPage2.Items[0].Id);
    Assert.False(popularPage2.HasMore);

    // Bookmarks exclude soft-deleted trip
    var bookmarks = (await feedService.ListBookmarksAsync(viewer.Id, null, null, default)).ThrowIfFailed().Value;
    Assert.Single(bookmarks.Items);
    Assert.Equal(tripOldPopular.Id, bookmarks.Items[0].Id);

    // Clone increments source CloneCount and creates Draft trip
    var cloned = (await cloneService.CloneAsync(viewer.Id, tripOldPopular.Id, new CloneTripRequest("Bản sao Hà Giang"), default)).ThrowIfFailed().Value;
    Assert.Equal("draft", cloned.Status);
    Assert.Equal("Bản sao Hà Giang", cloned.Title);
    Assert.Empty(cloned.AlertContactIds);
    Assert.False(cloned.LiveShare);
    Assert.Null(cloned.TrackingUrl);
    Assert.Equal(1, tripOldPopular.CloneCount);
  }
}
