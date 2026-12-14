using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using RoadMate.Application.Common;
using RoadMate.Application.Groups.DTOs.Requests;
using RoadMate.Application.Groups.Interfaces;
using RoadMate.Domain.Abstractions;
using RoadMate.Domain.Groups;
using RoadMate.Domain.Users;
using RoadMate.Tests.TestKit;

namespace RoadMate.Tests.Application;

public class PublicGroupServiceTests
{
  private static void SetCreatedAt(AuditableEntity entity, DateTimeOffset createdAt) =>
    typeof(AuditableEntity).GetProperty(nameof(AuditableEntity.CreatedAt))!.SetValue(entity, createdAt);

  private static void SetId(Entity entity, Guid id) =>
    typeof(Entity).GetProperty(nameof(Entity.Id))!.SetValue(entity, id);

  [Fact]
  public async Task Browse_public_groups_supports_all_filters_and_cursor_pagination()
  {
    var world = new World();
    var leader = world.AddUser("Trưởng đoàn Minh");
    var viewer = world.AddUser("Người xem");
    var publicGroupService = world.Get<IPublicGroupService>();

    var baseTime = world.Clock.Now;
    var departSoon = baseTime.AddDays(2);
    var departLater = baseTime.AddDays(10);

    Group SeedGroup(
      string name,
      Guid id,
      DateTimeOffset createdAt,
      GroupVisibility visibility = GroupVisibility.Public,
      RidePace pace = RidePace.Moderate,
      int? minBikeCc = 150,
      int maxMembers = 10,
      double originLat = 10.7769,
      double originLng = 106.7009,
      string? destName = "Đà Lạt",
      DateTimeOffset? departAt = null,
      string[]? tags = null,
      bool fillSlots = false,
      bool close = false,
      bool softDelete = false)
    {
      var group = Group.Create(leader.Id, name, null, null, null, departAt ?? departSoon, "C" + id.ToString("N")[..5].ToUpperInvariant(), createdAt).ThrowIfFailed().Value;
      SetId(group, id);
      SetCreatedAt(group, createdAt);
      group.UpdateSettings(
        leader.Id,
        new GroupSettingsUpdate(
          Visibility: visibility,
          Description: "Cung đường " + name,
          OriginName: "Sài Gòn",
          OriginLatitude: originLat,
          OriginLongitude: originLng,
          DestName: destName,
          MaxMembers: maxMembers,
          Pace: pace,
          MinBikeCc: minBikeCc,
          TagsCsv: tags is null ? null : GroupTags.Normalize(tags).Value,
          HasTags: tags is not null),
        createdAt).ThrowIfFailed();

      if (fillSlots)
      {
        for (var memberIndex = 1; memberIndex < maxMembers; memberIndex++)
          group.Join(Guid.NewGuid(), createdAt).ThrowIfFailed();
      }
      if (close) group.Close(leader.Id, createdAt).ThrowIfFailed();
      if (softDelete) group.SoftDelete(leader.Id, createdAt);

      world.Groups.Add(group);
      return group;
    }

    var idA = Guid.Parse("00000000-0000-0000-0000-000000000001");
    var idB = Guid.Parse("00000000-0000-0000-0000-000000000002");
    var idC = Guid.Parse("00000000-0000-0000-0000-000000000003");
    var idFull = Guid.Parse("00000000-0000-0000-0000-000000000004");

    SeedGroup("Đèo Bảo Lộc", idA, baseTime, pace: RidePace.Chill, minBikeCc: 125, tags: ["mountain", "camping"]);
    SeedGroup("Đà Lạt cuối tuần", idB, baseTime, pace: RidePace.Moderate, minBikeCc: 150, tags: ["mountain", "camp"]);
    SeedGroup("Hà Giang tốc độ", idC, baseTime.AddMinutes(5), pace: RidePace.Fast, minBikeCc: 300, originLat: 21.0285, originLng: 105.8542, destName: "Hà Giang", departAt: departLater, tags: ["pass"]);
    SeedGroup("Nhóm đã đầy", idFull, baseTime.AddMinutes(10), maxMembers: 2, fillSlots: true, tags: ["mountain"]);
    SeedGroup("Nhóm riêng tư", Guid.NewGuid(), baseTime.AddMinutes(11), visibility: GroupVisibility.Private);
    SeedGroup("Nhóm đã đóng", Guid.NewGuid(), baseTime.AddMinutes(12), close: true);
    SeedGroup("Nhóm đã xoá", Guid.NewGuid(), baseTime.AddMinutes(13), softDelete: true);

    // Default hasSlotsOnly=true returns idC, idB, idA (desc CreatedAt, Id)
    var page1 = (await publicGroupService.BrowsePublicAsync(viewer.Id, new PublicGroupFilterRequest { Limit = 2 }, default)).ThrowIfFailed().Value;
    Assert.Equal([idC, idB], page1.Items.Select(item => item.Id));
    Assert.True(page1.HasMore);
    Assert.NotNull(page1.NextCursor);

    var page2 = (await publicGroupService.BrowsePublicAsync(viewer.Id, new PublicGroupFilterRequest { Cursor = page1.NextCursor, Limit = 2 }, default)).ThrowIfFailed().Value;
    Assert.Equal([idA], page2.Items.Select(item => item.Id));
    Assert.False(page2.HasMore);
    Assert.Null(page2.NextCursor);

    // hasSlotsOnly=false includes full group
    var withFull = (await publicGroupService.BrowsePublicAsync(viewer.Id, new PublicGroupFilterRequest { HasSlotsOnly = false }, default)).ThrowIfFailed().Value;
    Assert.Contains(withFull.Items, item => item.Id == idFull && item.SlotsLeft == 0);

    // Filter by pace
    var chillOnly = (await publicGroupService.BrowsePublicAsync(viewer.Id, new PublicGroupFilterRequest { Pace = "chill" }, default)).ThrowIfFailed().Value;
    Assert.Equal([idA], chillOnly.Items.Select(item => item.Id));

    // Filter by minBikeCc / maxBikeCc
    var bigBikes = (await publicGroupService.BrowsePublicAsync(viewer.Id, new PublicGroupFilterRequest { MinBikeCc = 250 }, default)).ThrowIfFailed().Value;
    Assert.Equal([idC], bigBikes.Items.Select(item => item.Id));
    var under150 = (await publicGroupService.BrowsePublicAsync(viewer.Id, new PublicGroupFilterRequest { MaxBikeCc = 150 }, default)).ThrowIfFailed().Value;
    Assert.Equal([idB, idA], under150.Items.Select(item => item.Id));

    // Exact tag match ("camp" must NOT match "camping")
    var campTag = (await publicGroupService.BrowsePublicAsync(viewer.Id, new PublicGroupFilterRequest { Tag = "camp" }, default)).ThrowIfFailed().Value;
    Assert.Equal([idB], campTag.Items.Select(item => item.Id));

    // Geo radius filter near HCMC excludes Hanoi group
    var nearHcmc = (await publicGroupService.BrowsePublicAsync(viewer.Id, new PublicGroupFilterRequest { NearLat = 10.77, NearLng = 106.70, RadiusKm = 30 }, default)).ThrowIfFailed().Value;
    Assert.Equal([idB, idA], nearHcmc.Items.Select(item => item.Id));

    // Search text & depart window
    var searchHaGiang = (await publicGroupService.BrowsePublicAsync(viewer.Id, new PublicGroupFilterRequest { Q = "hà giang", DepartFrom = baseTime.AddDays(5).UtcDateTime }, default)).ThrowIfFailed().Value;
    Assert.Equal([idC], searchHaGiang.Items.Select(item => item.Id));

    // Validation rejections
    (await publicGroupService.BrowsePublicAsync(viewer.Id, new PublicGroupFilterRequest { Cursor = "!!!bad" }, default)).ShouldFailWith("INVALID_CURSOR");
    (await publicGroupService.BrowsePublicAsync(viewer.Id, new PublicGroupFilterRequest { Pace = "turbo" }, default)).ShouldFailWith("INVALID_RIDE_PACE");
    (await publicGroupService.BrowsePublicAsync(viewer.Id, new PublicGroupFilterRequest { NearLat = 10.5 }, default)).ShouldFailWith("INVALID_LOCATION");
    (await publicGroupService.BrowsePublicAsync(viewer.Id, new PublicGroupFilterRequest { NearLat = 10.5, NearLng = 106.5, RadiusKm = 0 }, default)).ShouldFailWith("INVALID_RADIUS");
  }

  [Fact]
  public async Task Public_group_dtos_leak_zero_private_safety_pii_or_invite_code()
  {
    var world = new World();
    var leader = world.AddUser("Trưởng đoàn Bảo", fcm: "fcm-secret-token", phone: "0988777666");
    leader.UpdateProfile(new ProfileUpdate(
      Name: "Trưởng đoàn Bảo",
      AvatarUrl: "https://cdn.example.com/a.jpg",
      BloodType: "O+",
      MedicalNotes: "Allergy penicillin",
      VehicleType: "Honda CB500X",
      PlateNumber: "59A3-99999",
      IdleMinutes: 20,
      CrashSensitivity: null,
      Language: null,
      Theme: null,
      FcmToken: null)).ThrowIfFailed();
    world.AddContact(leader, "0909123456");

    var viewer = world.AddUser("Khách xem");
    var plannedTrip = Make.ActiveTrip(leader.Id, liveShare: true, now: world.Clock.Now);
    plannedTrip.SetRoute("encoded_polyline_abc", 300, 420);
    world.Trips.Add(plannedTrip);

    var group = Group.Create(leader.Id, "Cung Đà Lạt", "Quán Cà Phê", 10.77, 106.70, world.Clock.Now.AddDays(3), "ZX98QK", world.Clock.Now).ThrowIfFailed().Value;
    group.ReportMemberLocation(leader.Id, Make.Point(10.8123, 106.7123), 77, world.Clock.Now).ThrowIfFailed();
    group.UpdateSettings(
      leader.Id,
      new GroupSettingsUpdate(Visibility: GroupVisibility.Public, PlannedTripId: plannedTrip.Id, Description: "Đi chill"),
      world.Clock.Now).ThrowIfFailed();
    world.Groups.Add(group);

    var publicGroupService = world.Get<IPublicGroupService>();
    var browseJson = JsonSerializer.Serialize((await publicGroupService.BrowsePublicAsync(viewer.Id, new PublicGroupFilterRequest(), default)).ThrowIfFailed().Value, new JsonSerializerOptions(JsonSerializerDefaults.Web));
    var detailJson = JsonSerializer.Serialize((await publicGroupService.GetPublicDetailAsync(viewer.Id, group.Id, default)).ThrowIfFailed().Value, new JsonSerializerOptions(JsonSerializerDefaults.Web));

    var forbiddenTokens = new[]
    {
      "trackingToken", "trackingExpiresAt", "bloodType", "medicalNotes", "plateNumber",
      "phone", "email", "emergencyContacts", "\"code\"", "fcmToken", "lastLat", "lastLng",
      "lastBattery", "stragglingSince", "ZX98QK", "0988777666", "59A3-99999", "Allergy penicillin",
      plannedTrip.TrackingToken!
    };

    foreach (var combinedJson in new[] { browseJson, detailJson })
    {
      foreach (var forbiddenToken in forbiddenTokens)
      {
        Assert.DoesNotContain(forbiddenToken, combinedJson, StringComparison.OrdinalIgnoreCase);
      }
    }
  }

  [Fact]
  public async Task Instant_join_vs_leader_approval_rejection_cancel_and_push_notifications()
  {
    var world = new World();
    var leader = world.AddUser("Leader", fcm: "fcm-leader");
    var instantRider = world.AddUser("Rider Nhanh", fcm: "fcm-rider-1");
    var pendingRider = world.AddUser("Rider Duyệt", fcm: "fcm-rider-2");
    var rejectedRider = world.AddUser("Rider Từ Chối", fcm: "fcm-rider-3");
    var cancelRider = world.AddUser("Rider Huỷ", fcm: "fcm-rider-4");

    var publicGroupService = world.Get<IPublicGroupService>();
    var joinRequestService = world.Get<IGroupJoinRequestService>();

    // Private group returns 404 GROUP_NOT_FOUND to avoid leaking group existence
    var privateGroup = Make.Group(leader.Id, "Nhóm kín");
    world.Groups.Add(privateGroup);
    (await publicGroupService.GetPublicDetailAsync(instantRider.Id, privateGroup.Id, default)).ShouldFailWith("GROUP_NOT_FOUND");
    (await joinRequestService.SubmitAsync(instantRider.Id, privateGroup.Id, new CreateJoinRequestRequest(), default)).ShouldFailWith("GROUP_NOT_FOUND");

    // 1. Instant-join public group (RequiresApproval = false)
    var openGroup = Make.Group(leader.Id, "Đoàn mở tự động");
    world.Groups.Add(openGroup);
    (await publicGroupService.UpdateSettingsAsync(leader.Id, openGroup.Id, new UpdateGroupSettingsRequest(Visibility: "public", RequiresApproval: false, MaxMembers: 5), default)).ThrowIfFailed();

    var instantResponse = (await joinRequestService.SubmitAsync(instantRider.Id, openGroup.Id, new CreateJoinRequestRequest("Xin đi cùng", "Winner X 150cc"), default)).ThrowIfFailed().Value;
    Assert.Equal("approved", instantResponse.Status);
    Assert.True(openGroup.IsMember(instantRider.Id));

    var detailAfterInstant = (await publicGroupService.GetPublicDetailAsync(instantRider.Id, openGroup.Id, default)).ThrowIfFailed().Value;
    Assert.Equal("member", detailAfterInstant.CallerJoinStatus);
    (await joinRequestService.SubmitAsync(instantRider.Id, openGroup.Id, new CreateJoinRequestRequest(), default)).ShouldFailWith("ALREADY_GROUP_MEMBER");

    // 2. Approval-required public group (RequiresApproval = true)
    var approvalGroup = Make.Group(leader.Id, "Đoàn cần duyệt");
    world.Groups.Add(approvalGroup);
    (await publicGroupService.UpdateSettingsAsync(leader.Id, approvalGroup.Id, new UpdateGroupSettingsRequest(Visibility: "public", RequiresApproval: true, MaxMembers: 5), default)).ThrowIfFailed();

    var pendingResponse = (await joinRequestService.SubmitAsync(pendingRider.Id, approvalGroup.Id, new CreateJoinRequestRequest("Chạy đều tay", "CB150R"), default)).ThrowIfFailed().Value;
    Assert.Equal("pending", pendingResponse.Status);
    Assert.False(approvalGroup.IsMember(pendingRider.Id));
    Assert.Contains(world.Push.Calls, call => call.Users.Contains(leader.Id) && call.Content.Data["type"] == "group_join_request");

    // Duplicate pending blocked
    (await joinRequestService.SubmitAsync(pendingRider.Id, approvalGroup.Id, new CreateJoinRequestRequest(), default)).ShouldFailWith("JOIN_REQUEST_ALREADY_PENDING");

    // Caller sees status = pending in /public detail and in /join-requests/mine
    var detailPending = (await publicGroupService.GetPublicDetailAsync(pendingRider.Id, approvalGroup.Id, default)).ThrowIfFailed().Value;
    Assert.Equal("pending", detailPending.CallerJoinStatus);
    Assert.Equal(pendingResponse.Id, detailPending.CallerPendingRequestId);

    var myRequests = (await joinRequestService.ListMineAsync(pendingRider.Id, default)).ThrowIfFailed().Value;
    Assert.Single(myRequests);
    Assert.Equal("pending", myRequests[0].Status);

    // Leader approves pendingRider -> member added + applicant pushed
    var approvedResponse = (await joinRequestService.ApproveAsync(leader.Id, approvalGroup.Id, pendingResponse.Id, default)).ThrowIfFailed().Value;
    Assert.Equal("approved", approvedResponse.Status);
    Assert.True(approvalGroup.IsMember(pendingRider.Id));
    Assert.Contains(world.Push.Calls, call => call.Users.Contains(pendingRider.Id) && call.Content.Data["type"] == "group_join_approved");

    // Leader rejects rejectedRider -> applicant pushed with reason
    var toReject = (await joinRequestService.SubmitAsync(rejectedRider.Id, approvalGroup.Id, new CreateJoinRequestRequest(), default)).ThrowIfFailed().Value;
    var rejectedResponse = (await joinRequestService.RejectAsync(leader.Id, approvalGroup.Id, toReject.Id, new RejectJoinRequestRequest("Xe dưới 150cc"), default)).ThrowIfFailed().Value;
    Assert.Equal("rejected", rejectedResponse.Status);
    Assert.Equal("Xe dưới 150cc", rejectedResponse.RejectionReason);
    Assert.Contains(world.Push.Calls, call => call.Users.Contains(rejectedRider.Id) && call.Content.Data["type"] == "group_join_rejected");

    // Cancel flow: only applicant can cancel own pending request
    var toCancel = (await joinRequestService.SubmitAsync(cancelRider.Id, approvalGroup.Id, new CreateJoinRequestRequest(), default)).ThrowIfFailed().Value;
    (await joinRequestService.CancelAsync(pendingRider.Id, approvalGroup.Id, toCancel.Id, default)).ShouldFailWith("JOIN_REQUEST_FORBIDDEN");
    (await joinRequestService.CancelAsync(cancelRider.Id, approvalGroup.Id, toCancel.Id, default)).ThrowIfFailed();

    // Leader lists by status filter
    var approvedList = (await joinRequestService.ListForGroupAsync(leader.Id, approvalGroup.Id, "approved", default)).ThrowIfFailed().Value;
    Assert.Single(approvedList);
    Assert.Equal(pendingRider.Id, approvedList[0].ApplicantId);
    (await joinRequestService.ListForGroupAsync(pendingRider.Id, approvalGroup.Id, "pending", default)).ShouldFailWith("NOT_GROUP_LEADER");
  }

  [Fact]
  public async Task Optimistic_concurrency_on_final_slot_retries_and_returns_group_full()
  {
    var world = new World();
    var leader = world.AddUser("Leader");
    var winnerApplicant = world.AddUser("Winner");
    var loserApplicant = world.AddUser("Loser");

    var group = Make.Group(leader.Id, "Đoàn 2 chỗ");
    group.UpdateSettings(leader.Id, new GroupSettingsUpdate(Visibility: GroupVisibility.Public, MaxMembers: 2, RequiresApproval: true), world.Clock.Now).ThrowIfFailed();
    world.Groups.Add(group);

    var joinRequestService = world.Get<IGroupJoinRequestService>();
    var winnerReq = (await joinRequestService.SubmitAsync(winnerApplicant.Id, group.Id, new CreateJoinRequestRequest(), default)).ThrowIfFailed().Value;
    var loserReq = (await joinRequestService.SubmitAsync(loserApplicant.Id, group.Id, new CreateJoinRequestRequest(), default)).ThrowIfFailed().Value;

    // Simulate concurrent approval: right before loserReq saves, winnerApplicant takes the last slot and xmin conflict fires!
    world.OnBeforeSave = () =>
    {
      // Roll back loser's uncommitted in-memory mutation, apply winner's commit, and throw ConcurrencyConflictException
      var loserMember = group.MemberOf(loserApplicant.Id);
      if (loserMember is not null) group.Leave(loserApplicant.Id, world.Clock.Now);
      var loserRequestEntity = world.JoinRequests.Single(request => request.Id == loserReq.Id);
      typeof(GroupJoinRequest).GetProperty(nameof(GroupJoinRequest.Status))!.SetValue(loserRequestEntity, JoinRequestStatus.Pending);

      group.Join(winnerApplicant.Id, world.Clock.Now).ThrowIfFailed();
      world.JoinRequests.Single(request => request.Id == winnerReq.Id).Approve(leader.Id, world.Clock.Now).ThrowIfFailed();
      throw new ConcurrencyConflictException(new InvalidOperationException("simulated xmin conflict"));
    };

    var loserResult = await joinRequestService.ApproveAsync(leader.Id, group.Id, loserReq.Id, default);
    loserResult.ShouldFailWith("GROUP_FULL");

    Assert.Equal(2, group.Members.Count);
    Assert.True(group.IsMember(winnerApplicant.Id));
    Assert.False(group.IsMember(loserApplicant.Id));
  }

  [Fact]
  public async Task UpdateSettings_and_join_request_edge_cases_enforce_authorization_and_status_rules()
  {
    var world = new World();
    var leader = world.AddUser("Leader");
    var other = world.AddUser("Other");
    var member = world.AddUser("Member");
    var publicGroupService = world.Get<IPublicGroupService>();
    var joinRequestService = world.Get<IGroupJoinRequestService>();

    var group = Make.Group(leader.Id, "Đoàn thử nghiệm");
    group.Join(member.Id, world.Clock.Now).ThrowIfFailed();
    world.Groups.Add(group);

    var leadersDraftTrip = Make.DraftTrip(leader.Id);
    var leadersFinishedTrip = Make.ActiveTrip(leader.Id, now: world.Clock.Now);
    leadersFinishedTrip.Finish(world.Clock.Now.AddHours(2)).ThrowIfFailed();
    var othersTrip = Make.DraftTrip(other.Id);
    world.Trips.AddRange([leadersDraftTrip, leadersFinishedTrip, othersTrip]);

    // Authorization on UpdateSettings
    (await publicGroupService.UpdateSettingsAsync(other.Id, group.Id, new UpdateGroupSettingsRequest(Visibility: "public"), default)).ShouldFailWith("GROUP_NOT_FOUND");
    (await publicGroupService.UpdateSettingsAsync(member.Id, group.Id, new UpdateGroupSettingsRequest(Visibility: "public"), default)).ShouldFailWith("NOT_GROUP_LEADER");

    // PlannedTripId checks
    (await publicGroupService.UpdateSettingsAsync(leader.Id, group.Id, new UpdateGroupSettingsRequest(PlannedTripId: Guid.NewGuid()), default)).ShouldFailWith("TRIP_NOT_FOUND");
    (await publicGroupService.UpdateSettingsAsync(leader.Id, group.Id, new UpdateGroupSettingsRequest(PlannedTripId: othersTrip.Id), default)).ShouldFailWith("TRIP_NOT_FOUND");
    (await publicGroupService.UpdateSettingsAsync(leader.Id, group.Id, new UpdateGroupSettingsRequest(PlannedTripId: leadersFinishedTrip.Id), default)).ShouldFailWith("TRIP_FINISHED");

    var updated = (await publicGroupService.UpdateSettingsAsync(
      leader.Id,
      group.Id,
      new UpdateGroupSettingsRequest(Visibility: "public", PlannedTripId: leadersDraftTrip.Id, MaxMembers: 3, Tags: ["Pass", "Weekend"]),
      default)).ThrowIfFailed().Value;
    Assert.Equal("public", updated.Visibility);
    Assert.Equal(leadersDraftTrip.Id, updated.PlannedTripId);
    Assert.Equal(["pass", "weekend"], updated.Tags);

    // Clearing tags with empty list
    var cleared = (await publicGroupService.UpdateSettingsAsync(leader.Id, group.Id, new UpdateGroupSettingsRequest(Tags: []), default)).ThrowIfFailed().Value;
    Assert.Empty(cleared.Tags!);

    // Pending request cannot be approved after group closes
    var req = (await joinRequestService.SubmitAsync(other.Id, group.Id, new CreateJoinRequestRequest(), default)).ThrowIfFailed().Value;
    group.Close(leader.Id, world.Clock.Now).ThrowIfFailed();
    (await joinRequestService.ApproveAsync(leader.Id, group.Id, req.Id, default)).ShouldFailWith("GROUP_CLOSED");
    (await joinRequestService.SubmitAsync(Guid.NewGuid(), group.Id, new CreateJoinRequestRequest(), default)).ShouldFailWith("USER_NOT_SYNCED");

    // Invalid status query rejected
    (await joinRequestService.ListForGroupAsync(leader.Id, group.Id, "invalid_status", default)).ShouldFailWith("INVALID_JOIN_REQUEST_STATUS");
  }

  [Fact]
  public void Validators_reject_invalid_settings_and_join_request_payloads()
  {
    var settingsValidator = new RoadMate.Application.Groups.Validators.UpdateGroupSettingsRequestValidator();
    settingsValidator.Validate(new UpdateGroupSettingsRequest(Visibility: "friends")).ShouldFailWith("INVALID_GROUP_VISIBILITY");
    settingsValidator.Validate(new UpdateGroupSettingsRequest(Pace: "supersonic")).ShouldFailWith("INVALID_RIDE_PACE");
    settingsValidator.Validate(new UpdateGroupSettingsRequest(MaxMembers: 1)).ShouldFailWith("INVALID_MAX_MEMBERS");
    settingsValidator.Validate(new UpdateGroupSettingsRequest(MaxMembers: 25)).ShouldFailWith("INVALID_MAX_MEMBERS");
    settingsValidator.Validate(new UpdateGroupSettingsRequest(OriginLat: 10.5)).ShouldFailWith("INVALID_LOCATION");
    Assert.True(settingsValidator.Validate(new UpdateGroupSettingsRequest(Visibility: "public", Pace: "chill", MaxMembers: 12, MinBikeCc: 150)).IsValid);

    var joinValidator = new RoadMate.Application.Groups.Validators.CreateJoinRequestRequestValidator();
    joinValidator.Validate(new CreateJoinRequestRequest(Message: new string('x', 501))).ShouldFailWith("JOIN_MESSAGE_TOO_LONG");
    joinValidator.Validate(new CreateJoinRequestRequest(BikeSnapshot: new string('x', 121))).ShouldFailWith("BIKE_SNAPSHOT_TOO_LONG");
    Assert.True(joinValidator.Validate(new CreateJoinRequestRequest("Xin đi cùng", "Honda Winner X 150cc")).IsValid);

    var rejectValidator = new RoadMate.Application.Groups.Validators.RejectJoinRequestRequestValidator();
    rejectValidator.Validate(new RejectJoinRequestRequest(new string('x', 301))).ShouldFailWith("REJECTION_REASON_TOO_LONG");
    Assert.True(rejectValidator.Validate(new RejectJoinRequestRequest("Đoàn ưu tiên xe >= 150cc")).IsValid);
  }
}
