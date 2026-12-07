using System;
using System.Threading.Tasks;
using RoadMate.Application.Social.DTOs.Requests;
using RoadMate.Application.Social.Interfaces;
using RoadMate.Domain.Trips;
using RoadMate.Domain.Users;
using RoadMate.Tests.TestKit;

namespace RoadMate.Tests.Application;

public sealed class UserProfileServiceTests
{
  private static Trip CreateFinishedTrip(World world, Guid ownerId, DateTimeOffset now, double distanceKm = 150)
  {
    var trip = Make.ActiveTrip(ownerId, now: now);
    trip.Finish(now.AddHours(3), TimeSpan.FromHours(2), new TripStatisticsValues(distanceKm, 180, 15, 0, 75, 50, 1000, 0))
      .ThrowIfFailed();
    world.Trips.Add(trip);
    return trip;
  }

  [Fact]
  public async Task Viewer_can_view_another_users_public_profile_with_aggregated_public_trip_stats()
  {
    var world = new World();
    var target = world.AddUser("Trần Minh Khôi", phone: "0912345678");
    target.UpdateProfile(new ProfileUpdate(
      Name: "Trần Minh Khôi",
      AvatarUrl: "https://cdn.example.com/khoi.jpg",
      BloodType: "O+",
      MedicalNotes: "Dị ứng thuốc kháng sinh",
      VehicleType: "motorbike",
      PlateNumber: "59X1-123.45",
      IdleMinutes: 10,
      CrashSensitivity: CrashSensitivity.High,
      Language: "vi",
      Theme: "dark",
      FcmToken: null)).ThrowIfFailed();

    var viewer = world.AddUser("Lê Thu Hà");

    // 2 finished public trips
    var pubTrip1 = CreateFinishedTrip(world, target.Id, world.Clock.Now);
    var pubTrip2 = CreateFinishedTrip(world, target.Id, world.Clock.Now.AddDays(-1));

    // 1 finished private trip, 1 draft trip, 1 active trip, 1 soft-deleted public trip (must NOT be counted)
    CreateFinishedTrip(world, target.Id, world.Clock.Now);
    world.Trips.Add(Make.DraftTrip(target.Id));
    world.Trips.Add(Make.ActiveTrip(target.Id, now: world.Clock.Now));
    var deletedPublic = CreateFinishedTrip(world, target.Id, world.Clock.Now);

    var visibilitySvc = world.Get<ITripVisibilityService>();
    var interactionSvc = world.Get<ITripInteractionService>();
    var cloneSvc = world.Get<ITripCloneService>();

    (await visibilitySvc.UpdateVisibilityAsync(target.Id, pubTrip1.Id, new UpdateTripVisibilityRequest("public", "Đà Lạt", null, ["dalat"]), default)).ThrowIfFailed();
    (await visibilitySvc.UpdateVisibilityAsync(target.Id, pubTrip2.Id, new UpdateTripVisibilityRequest("public", "Vũng Tàu", null, ["bien"]), default)).ThrowIfFailed();
    (await visibilitySvc.UpdateVisibilityAsync(target.Id, deletedPublic.Id, new UpdateTripVisibilityRequest("public", "Deleted", null, null), default)).ThrowIfFailed();
    deletedPublic.SoftDelete(target.Id, world.Clock.Now);

    (await interactionSvc.LikeAsync(viewer.Id, pubTrip1.Id, default)).ThrowIfFailed();
    (await cloneSvc.CloneAsync(viewer.Id, pubTrip1.Id, null, default)).ThrowIfFailed();

    var profileSvc = world.Get<IUserProfileService>();
    var profile = (await profileSvc.GetProfileAsync(viewer.Id, target.Id)).ThrowIfFailed().Value;

    Assert.Equal(target.Id, profile.Id);
    Assert.Equal("Trần Minh Khôi", profile.Name);
    Assert.Equal("https://cdn.example.com/khoi.jpg", profile.AvatarUrl);
    Assert.Equal("motorbike", profile.VehicleType);
    Assert.False(profile.IsSelf);
    Assert.Equal(2, profile.Stats.PublicTripCount);
    Assert.Equal(Math.Round(pubTrip1.DistanceKm + pubTrip2.DistanceKm, 2), profile.Stats.TotalPublicDistanceKm);
    Assert.Equal(1, profile.Stats.TotalLikesReceived);
    Assert.Equal(1, profile.Stats.TotalClonesReceived);

    // Viewing own profile sets IsSelf = true
    var selfProfile = (await profileSvc.GetProfileAsync(target.Id, target.Id)).ThrowIfFailed().Value;
    Assert.True(selfProfile.IsSelf);
  }

  [Fact]
  public async Task Missing_or_soft_deleted_user_returns_user_not_found()
  {
    var world = new World();
    var viewer = world.AddUser("Viewer");
    var deletedUser = world.AddUser("Deleted");
    deletedUser.SoftDelete(deletedUser.Id, world.Clock.Now);

    var profileSvc = world.Get<IUserProfileService>();

    (await profileSvc.GetProfileAsync(viewer.Id, Guid.NewGuid())).ShouldFailWith("USER_NOT_FOUND");
    (await profileSvc.GetProfileAsync(viewer.Id, deletedUser.Id)).ShouldFailWith("USER_NOT_FOUND");
    (await profileSvc.ListPublicTripsAsync(viewer.Id, Guid.NewGuid(), null, null, 10)).ShouldFailWith("USER_NOT_FOUND");
    (await profileSvc.ListPublicTripsAsync(viewer.Id, deletedUser.Id, null, null, 10)).ShouldFailWith("USER_NOT_FOUND");
  }

  [Fact]
  public async Task Viewer_can_list_another_users_public_trips_only()
  {
    var world = new World();
    var target = world.AddUser("Rider");
    var other = world.AddUser("Other");
    var viewer = world.AddUser("Viewer");

    var targetPublic = CreateFinishedTrip(world, target.Id, world.Clock.Now);
    CreateFinishedTrip(world, target.Id, world.Clock.Now);
    var otherPublic = CreateFinishedTrip(world, other.Id, world.Clock.Now);

    var visibilitySvc = world.Get<ITripVisibilityService>();
    (await visibilitySvc.UpdateVisibilityAsync(target.Id, targetPublic.Id, new UpdateTripVisibilityRequest("public", "Chuyến công khai", null, null), default)).ThrowIfFailed();
    (await visibilitySvc.UpdateVisibilityAsync(other.Id, otherPublic.Id, new UpdateTripVisibilityRequest("public", "Của người khác", null, null), default)).ThrowIfFailed();

    var profileSvc = world.Get<IUserProfileService>();
    var page = (await profileSvc.ListPublicTripsAsync(viewer.Id, target.Id, "recent", null, 10)).ThrowIfFailed().Value;

    Assert.Single(page.Items);
    Assert.Equal(targetPublic.Id, page.Items[0].Id);
    Assert.Equal(target.Id, page.Items[0].Owner.Id);
  }
}
