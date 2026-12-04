using System;
using System.Linq;
using RoadMate.Domain.Social;
using RoadMate.Domain.Trips;
using RoadMate.Domain.Users;
using RoadMate.Domain.ValueObjects;
using RoadMate.Tests.TestKit;

namespace RoadMate.Tests.Domain;

public class TripSocialTests
{
  [Fact]
  public void UpdateVisibility_strictly_requires_finished_trip_for_public_or_followers()
  {
    var ownerId = Guid.NewGuid();
    var now = Make.Now;

    var draftTrip = Make.DraftTrip(ownerId);
    draftTrip.UpdateVisibility(TripVisibility.Public, "caption", null, null, now).ShouldFailWith("TRIP_NOT_FINISHED");
    draftTrip.UpdateVisibility(TripVisibility.Followers, "caption", null, null, now).ShouldFailWith("TRIP_NOT_FINISHED");
    draftTrip.UpdateVisibility(TripVisibility.Private, null, null, null, now).ThrowIfFailed();

    var activeTrip = Make.ActiveTrip(ownerId, now: now);
    activeTrip.UpdateVisibility(TripVisibility.Public, "caption", null, null, now).ShouldFailWith("TRIP_CANNOT_PUBLISH_ACTIVE");
    activeTrip.UpdateVisibility(TripVisibility.Followers, "caption", null, null, now).ShouldFailWith("TRIP_CANNOT_PUBLISH_ACTIVE");
    activeTrip.UpdateVisibility(TripVisibility.Private, null, null, null, now).ThrowIfFailed();

    activeTrip.Finish(now.AddHours(2), TimeSpan.FromHours(1)).ThrowIfFailed();
    activeTrip.UpdateVisibility(TripVisibility.Public, "  Đẹp quá  ", null, "ha-giang,pass", now.AddHours(3)).ThrowIfFailed();

    Assert.Equal(TripVisibility.Public, activeTrip.Visibility);
    Assert.Equal("Đẹp quá", activeTrip.ShareCaption);
    Assert.Equal("ha-giang,pass", activeTrip.TagsCsv);
    Assert.Equal(now.AddHours(3), activeTrip.PublishedAt);

    // Re-publishing later keeps original PublishedAt
    activeTrip.UpdateVisibility(TripVisibility.Private, null, null, null, now.AddHours(4)).ThrowIfFailed();
    activeTrip.UpdateVisibility(TripVisibility.Followers, "Cập nhật", null, null, now.AddHours(5)).ThrowIfFailed();
    Assert.Equal(now.AddHours(3), activeTrip.PublishedAt);
  }

  [Fact]
  public void CloneFor_copies_only_route_fields_and_clears_private_and_transient_state()
  {
    var ownerId = Guid.NewGuid();
    var clonerId = Guid.NewGuid();
    var contactId = Guid.NewGuid();
    var groupId = Guid.NewGuid();
    var now = Make.Now;

    var details = new TripDetails(
      "Đà Lạt 3 ngày",
      "Sài Gòn",
      Make.Point(10.77, 106.70),
      "Đà Lạt",
      Make.Point(11.94, 108.45),
      "poly_abc",
      310.5,
      450,
      AvoidHighway: true,
      AvoidToll: true,
      ExpectedReturnTime: now.AddDays(2),
      IdleMinutes: 20,
      CrashSensitivity: CrashSensitivity.High,
      LiveShare: true);

    var sourceTrip = Trip.Create(
      ownerId,
      details,
      [Make.Waypoint("Bảo Lộc", 15), Make.Waypoint("Di Linh", 10)],
      [contactId]).ThrowIfFailed().Value;

    sourceTrip.AttachGroup(groupId).ThrowIfFailed();
    sourceTrip.Start(now).ThrowIfFailed();
    sourceTrip.ApplyLivePosition(Make.Point(10.8, 106.8), 45, 80, true, now, now);
    sourceTrip.MarkLostSignalRaised(now.AddMinutes(5));
    sourceTrip.Finish(now.AddHours(5), TimeSpan.FromHours(2), new TripStatisticsValues(312, 300, 30, 2, 75, 50, 1500, 1)).ThrowIfFailed();
    sourceTrip.UpdateVisibility(TripVisibility.Public, "Tuyệt vời", "users/u1/trips/t1/cover.jpg", "dalat", now.AddHours(6)).ThrowIfFailed();

    var clonedTrip = sourceTrip.CloneFor(clonerId, "  Đà Lạt bản sao  ");

    Assert.NotEqual(sourceTrip.Id, clonedTrip.Id);
    Assert.Equal(clonerId, clonedTrip.OwnerId);
    Assert.Equal(sourceTrip.Id, clonedTrip.SourceTripId);
    Assert.Equal("Đà Lạt bản sao", clonedTrip.Title);
    Assert.Equal(TripStatus.Draft, clonedTrip.Status);
    Assert.Equal(TripVisibility.Private, clonedTrip.Visibility);
    Assert.Equal("Sài Gòn", clonedTrip.OriginName);
    Assert.Equal("Đà Lạt", clonedTrip.DestName);
    Assert.Equal("poly_abc", clonedTrip.PlannedPolyline);
    Assert.Equal(310.5, clonedTrip.DistanceKm);
    Assert.Equal(450, clonedTrip.EtaMinutes);
    Assert.True(clonedTrip.AvoidHighway);
    Assert.True(clonedTrip.AvoidToll);

    Assert.Equal(2, clonedTrip.Waypoints.Count);
    Assert.All(clonedTrip.Waypoints, waypoint =>
    {
      Assert.Equal(clonedTrip.Id, waypoint.TripId);
      Assert.DoesNotContain(sourceTrip.Waypoints, sourceWaypoint => sourceWaypoint.Id == waypoint.Id);
    });

    Assert.Null(clonedTrip.ExpectedReturnTime);
    Assert.Null(clonedTrip.IdleMinutes);
    Assert.Null(clonedTrip.CrashSensitivity);
    Assert.False(clonedTrip.LiveShare);
    Assert.Null(clonedTrip.TrackingToken);
    Assert.Null(clonedTrip.TrackingExpiresAt);
    Assert.Null(clonedTrip.GroupId);
    Assert.Null(clonedTrip.Stats);
    Assert.Null(clonedTrip.Live);
    Assert.Null(clonedTrip.PublishedAt);
    Assert.Null(clonedTrip.ShareCaption);
    Assert.Null(clonedTrip.CoverMediaPath);
    Assert.Null(clonedTrip.TagsCsv);
    Assert.Empty(clonedTrip.Recipients);
    Assert.False(clonedTrip.LostSignalAlertOpen);
    Assert.Equal(0, clonedTrip.LikeCount);
    Assert.Equal(0, clonedTrip.CommentCount);
    Assert.Equal(0, clonedTrip.BookmarkCount);
    Assert.Equal(0, clonedTrip.CloneCount);
  }

  [Fact]
  public void TripComment_validates_content_requirements()
  {
    TripComment.Create(Guid.NewGuid(), Guid.NewGuid(), null, "   ").ShouldFailWith("COMMENT_CONTENT_REQUIRED");
    TripComment.Create(Guid.NewGuid(), Guid.NewGuid(), null, new string('a', 1001)).ShouldFailWith("COMMENT_CONTENT_TOO_LONG");

    var comment = TripComment.Create(Guid.NewGuid(), Guid.NewGuid(), null, "  Cung đẹp quá  ").ThrowIfFailed().Value;
    Assert.Equal("Cung đẹp quá", comment.Content);
  }
}
