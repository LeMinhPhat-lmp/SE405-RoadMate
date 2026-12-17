using System;
using RoadMate.Domain.Admin;
using RoadMate.Domain.Alerts;
using RoadMate.Domain.Common;
using RoadMate.Domain.Groups;
using RoadMate.Domain.Trips;
using RoadMate.Domain.Users;
using RoadMate.Tests.TestKit;

namespace RoadMate.Tests.Domain;

public sealed class AdminDomainTests
{
  [Fact]
  public void User_role_and_ban_lifecycle_enforces_invariants()
  {
    var user = Make.User();
    var adminId = Guid.NewGuid();
    var now = Make.Now;

    Assert.Equal(UserRole.User, user.Role);
    Assert.False(user.IsAdmin);
    Assert.False(user.IsBanned);

    Assert.True(user.SetRole(UserRole.Admin, now));
    Assert.True(user.IsAdmin);
    Assert.False(user.SetRole(UserRole.Admin, now.AddSeconds(1)));

    Assert.True(user.SetRole(UserRole.User, now.AddSeconds(2)));
    Assert.False(user.IsAdmin);

    // Ban reason too long rejected
    user.Ban(adminId, new string('x', AdminErrors.MaxBanReasonLength + 1), now).ShouldFailWith("BAN_REASON_TOO_LONG");

    // Ban succeeds
    user.Ban(adminId, "  Spam nội dung  ", now.AddMinutes(1)).ThrowIfFailed();
    Assert.True(user.IsBanned);
    Assert.Equal("Spam nội dung", user.BanReason);
    Assert.Equal(adminId, user.BannedBy);
    Assert.Equal(now.AddMinutes(1), user.BannedAt);

    // Double ban rejected
    user.Ban(adminId, "Again", now.AddMinutes(2)).ShouldFailWith("USER_ALREADY_BANNED");

    // Unban succeeds
    user.Unban(now.AddMinutes(3)).ThrowIfFailed();
    Assert.False(user.IsBanned);
    Assert.Null(user.BanReason);
    Assert.Null(user.BannedBy);
    Assert.Null(user.BannedAt);

    // Unban when not banned rejected
    user.Unban(now.AddMinutes(4)).ShouldFailWith("USER_NOT_BANNED");
  }

  [Fact]
  public void Group_ForceClose_and_Trip_ForceUnpublish_and_AdminAlertClose_work_as_expected()
  {
    var ownerId = Guid.NewGuid();
    var now = Make.Now;

    var group = Make.Group(ownerId);
    group.ForceClose(now).ThrowIfFailed();
    Assert.Equal(GroupStatus.Closed, group.Status);

    var trip = Make.ActiveTrip(ownerId, now: now);
    trip.Finish(now.AddHours(1)).ThrowIfFailed();
    trip.UpdateVisibility(TripVisibility.Public, "Public ride", null, "dalat", now.AddHours(1)).ThrowIfFailed();
    Assert.Equal(TripVisibility.Public, trip.Visibility);
    trip.ForceUnpublish(now.AddHours(2)).ThrowIfFailed();
    Assert.Equal(TripVisibility.Private, trip.Visibility);

    var alert = Make.Alert(AlertType.Sos, trip.Id, ownerId);
    alert.Close(AlertStatus.Resolved, AlertResolver.Admin, now.AddHours(2)).ThrowIfFailed();
    Assert.Equal(AlertStatus.Resolved, alert.Status);
    Assert.Equal(AlertResolver.Admin, alert.ResolvedBy);
    Assert.Equal("admin", EnumWire.ToWire(AlertResolver.Admin));
  }

  [Fact]
  public void AdminAuditLog_truncates_oversized_summary_and_metadata()
  {
    var actorId = Guid.NewGuid();
    var log = AdminAuditLog.Record(
      actorId,
      " user.banned ",
      " user ",
      " target-1 ",
      new string('a', AdminErrors.MaxAuditSummaryLength + 50),
      new string('b', AdminErrors.MaxAuditMetadataLength + 50));

    Assert.Equal(actorId, log.ActorUserId);
    Assert.Equal("user.banned", log.Action);
    Assert.Equal("user", log.TargetType);
    Assert.Equal("target-1", log.TargetId);
    Assert.Equal(AdminErrors.MaxAuditSummaryLength, log.Summary.Length);
    Assert.Equal(AdminErrors.MaxAuditMetadataLength, log.MetadataJson!.Length);
  }
}
