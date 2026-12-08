using System;
using RoadMate.Domain.Groups;
using RoadMate.Tests.TestKit;

namespace RoadMate.Tests.Domain;

public class PublicGroupDomainTests
{
  private static readonly DateTimeOffset BaseTime = Make.Now;

  [Fact]
  public void Group_defaults_to_private_moderate_ten_members_approval_required()
  {
    var group = Make.Group();

    Assert.Equal(GroupVisibility.Private, group.Visibility);
    Assert.Equal(RidePace.Moderate, group.Pace);
    Assert.Equal(Group.DefaultMaxMembers, group.MaxMembers);
    Assert.True(group.RequiresApproval);
    Assert.Null(group.TagsCsv);
  }

  [Fact]
  public void UpdateSettings_applies_valid_settings_for_leader()
  {
    var group = Make.Group();
    var plannedTripId = Guid.NewGuid();
    var validCoverPath = GroupMediaPaths.BuildCoverPath(group.Id, ".jpg");
    var normalizedTags = GroupTags.Normalize([" Mountain ", "CAMPING", "mountain", "Weekend"]).ThrowIfFailed().Value;

    var updateResult = group.UpdateSettings(
      group.LeaderId,
      new GroupSettingsUpdate(
        Visibility: GroupVisibility.Public,
        Description: "  Cung đường Đà Lạt cuối tuần  ",
        CoverMediaPath: validCoverPath,
        OriginName: "TP.HCM",
        OriginLatitude: 10.7769,
        OriginLongitude: 106.7009,
        DestName: "Đà Lạt",
        DestLatitude: 11.9404,
        DestLongitude: 108.4583,
        PlannedTripId: plannedTripId,
        MaxMembers: 15,
        Pace: RidePace.Chill,
        MinBikeCc: 150,
        RequiresApproval: false,
        TagsCsv: normalizedTags,
        HasTags: true),
      BaseTime.AddMinutes(5));

    updateResult.ThrowIfFailed();
    Assert.Equal(GroupVisibility.Public, group.Visibility);
    Assert.Equal("Cung đường Đà Lạt cuối tuần", group.Description);
    Assert.Equal(validCoverPath, group.CoverMediaPath);
    Assert.Equal("TP.HCM", group.OriginName);
    Assert.Equal(10.7769, group.OriginLat);
    Assert.Equal(106.7009, group.OriginLng);
    Assert.Equal("Đà Lạt", group.DestName);
    Assert.Equal(plannedTripId, group.PlannedTripId);
    Assert.Equal(15, group.MaxMembers);
    Assert.Equal(RidePace.Chill, group.Pace);
    Assert.Equal(150, group.MinBikeCc);
    Assert.False(group.RequiresApproval);
    Assert.Equal("mountain,camping,weekend", group.TagsCsv);
    Assert.Equal(["mountain", "camping", "weekend"], GroupTags.Parse(group.TagsCsv));
  }

  [Fact]
  public void UpdateSettings_enforces_leader_status_bounds_and_coordinates()
  {
    var group = Make.Group();
    var memberId = Guid.NewGuid();
    group.Join(memberId, BaseTime).ThrowIfFailed();
    var thirdMemberId = Guid.NewGuid();
    group.Join(thirdMemberId, BaseTime).ThrowIfFailed();

    group.UpdateSettings(memberId, new GroupSettingsUpdate(Visibility: GroupVisibility.Public), BaseTime)
      .ShouldFailWith("NOT_GROUP_LEADER");

    group.UpdateSettings(group.LeaderId, new GroupSettingsUpdate(MaxMembers: 1), BaseTime)
      .ShouldFailWith("INVALID_MAX_MEMBERS");
    group.UpdateSettings(group.LeaderId, new GroupSettingsUpdate(MaxMembers: 21), BaseTime)
      .ShouldFailWith("INVALID_MAX_MEMBERS");
    group.UpdateSettings(group.LeaderId, new GroupSettingsUpdate(MaxMembers: 2), BaseTime)
      .ShouldFailWith("INVALID_MAX_MEMBERS");

    group.UpdateSettings(group.LeaderId, new GroupSettingsUpdate(OriginLatitude: 10.5), BaseTime)
      .ShouldFailWith("INVALID_LOCATION");
    group.UpdateSettings(group.LeaderId, new GroupSettingsUpdate(DestLatitude: 99, DestLongitude: 106), BaseTime)
      .ShouldFailWith("INVALID_LOCATION");
    group.UpdateSettings(group.LeaderId, new GroupSettingsUpdate(MinBikeCc: 0), BaseTime)
      .ShouldFailWith("INVALID_MIN_BIKE_CC");

    group.Close(group.LeaderId, BaseTime).ThrowIfFailed();
    group.UpdateSettings(group.LeaderId, new GroupSettingsUpdate(Visibility: GroupVisibility.Public), BaseTime)
      .ShouldFailWith("GROUP_CLOSED");
  }

  [Fact]
  public void GroupTags_rejects_csv_over_300_chars()
  {
    var longTags = new[] { new string('a', 160), new string('b', 160) };
    GroupTags.Normalize(longTags).ShouldFailWith("TAGS_TOO_LONG");
  }

  [Fact]
  public void GroupJoinRequest_state_transitions_enforce_invariants()
  {
    var groupId = Guid.NewGuid();
    var applicantId = Guid.NewGuid();
    var leaderId = Guid.NewGuid();

    var pending = GroupJoinRequest.CreatePending(groupId, applicantId, "  Chạy đèo cẩn thận  ", "Honda Winner X 150cc").ThrowIfFailed().Value;
    Assert.Equal(JoinRequestStatus.Pending, pending.Status);
    Assert.Equal("Chạy đèo cẩn thận", pending.Message);
    Assert.Equal("Honda Winner X 150cc", pending.BikeSnapshot);

    // Non-applicant cannot cancel
    pending.Cancel(leaderId, BaseTime).ShouldFailWith("JOIN_REQUEST_FORBIDDEN");

    // Approve succeeds once, then rejects further transitions
    pending.Approve(leaderId, BaseTime.AddMinutes(1)).ThrowIfFailed();
    Assert.Equal(JoinRequestStatus.Approved, pending.Status);
    Assert.Equal(leaderId, pending.ReviewedByUserId);
    pending.Approve(leaderId, BaseTime.AddMinutes(2)).ShouldFailWith("JOIN_REQUEST_NOT_PENDING");
    pending.Reject(leaderId, "full", BaseTime.AddMinutes(2)).ShouldFailWith("JOIN_REQUEST_NOT_PENDING");
    pending.Cancel(applicantId, BaseTime.AddMinutes(2)).ShouldFailWith("JOIN_REQUEST_NOT_PENDING");

    // Reject records reason
    var toReject = GroupJoinRequest.CreatePending(groupId, applicantId, null, null).ThrowIfFailed().Value;
    toReject.Reject(leaderId, "  Không đủ cc  ", BaseTime).ThrowIfFailed();
    Assert.Equal(JoinRequestStatus.Rejected, toReject.Status);
    Assert.Equal("Không đủ cc", toReject.RejectionReason);

    // Cancel transitions pending to cancelled
    var toCancel = GroupJoinRequest.CreatePending(groupId, applicantId, null, null).ThrowIfFailed().Value;
    toCancel.Cancel(applicantId, BaseTime).ThrowIfFailed();
    Assert.Equal(JoinRequestStatus.Cancelled, toCancel.Status);
  }
}
