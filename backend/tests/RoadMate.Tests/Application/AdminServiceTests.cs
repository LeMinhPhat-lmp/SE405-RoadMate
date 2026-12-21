using System;
using System.Linq;
using System.Threading.Tasks;
using RoadMate.Application.Abstractions.Identity;
using RoadMate.Application.Accounts.DTOs.Requests;
using RoadMate.Application.Accounts.DTOs.Responses;
using RoadMate.Application.Accounts.Interfaces;
using RoadMate.Application.Admin.DTOs.Requests;
using RoadMate.Application.Admin.DTOs.Responses;
using RoadMate.Application.Admin.Interfaces;
using RoadMate.Application.Admin.Validators;
using RoadMate.Domain.Alerts;
using RoadMate.Domain.Groups;
using RoadMate.Domain.Social;
using RoadMate.Domain.Trips;
using RoadMate.Domain.Users;
using RoadMate.Tests.TestKit;

namespace RoadMate.Tests.Application;

public sealed class AdminServiceTests
{
  [Fact]
  public async Task AuthSync_promotes_bootstrap_admin_by_email_uid_or_claim_and_blocks_banned_user()
  {
    var w = new World(adminBootstrap: o =>
    {
      o.BootstrapEmails = ["boss@roadmate.vn"];
      o.BootstrapFirebaseUids = ["uid-root"];
    });
    var auth = w.Get<IAuthService>();

    var byEmail = (await auth.SyncAsync(new TokenIdentity("uid-1", "BOSS@roadmate.vn", "Boss", null), new SyncRequest(null, null), default)).ThrowIfFailed().Value;
    Assert.Equal("admin", byEmail.Role);
    Assert.Contains(w.AdminClaimsSync.Calls, c => c.FirebaseUid == "uid-1" && c.Role == UserRole.Admin);

    var byUid = (await auth.SyncAsync(new TokenIdentity("uid-root", "x@y.vn", "Root", null), new SyncRequest(null, null), default)).ThrowIfFailed().Value;
    Assert.Equal("admin", byUid.Role);

    var byClaim = (await auth.SyncAsync(new TokenIdentity("uid-claim", "c@y.vn", "ClaimAdmin", null, ClaimRole: "admin"), new SyncRequest(null, null), default)).ThrowIfFailed().Value;
    Assert.Equal("admin", byClaim.Role);

    var normal = (await auth.SyncAsync(new TokenIdentity("uid-normal", "u@y.vn", "Rider", null), new SyncRequest(null, null), default)).ThrowIfFailed().Value;
    Assert.Equal("user", normal.Role);

    // Ban normal user and confirm subsequent sync is rejected
    var adminSvc = w.Get<IAdminUserService>();
    (await adminSvc.BanUserAsync(byEmail.Id, normal.Id, new BanUserRequest("Vi phạm"), default)).ThrowIfFailed();
    (await auth.SyncAsync(new TokenIdentity("uid-normal", "u@y.vn", "Rider", null), new SyncRequest(null, null), default))
      .ShouldFailWith("USER_BANNED");
  }

  [Fact]
  public async Task AdminUserService_enforces_role_guards_ban_guards_cache_invalidation_and_audit_logs()
  {
    var w = new World();
    var admin1 = w.AddAdmin("Admin One");
    var user = w.AddUser("Rider Two");
    var svc = w.Get<IAdminUserService>();

    // Cannot demote self
    (await svc.UpdateRoleAsync(admin1.Id, admin1.Id, new UpdateUserRoleRequest("user"), default))
      .ShouldFailWith("CANNOT_DEMOTE_SELF");

    // Promote user -> admin
    var promoted = (await svc.UpdateRoleAsync(admin1.Id, user.Id, new UpdateUserRoleRequest("admin"), default)).ThrowIfFailed().Value;
    Assert.Equal("admin", promoted.Role);
    Assert.Contains(UserContextCacheKeys.AuthContext(user.FirebaseUid), w.Cache.RemovedKeys);
    Assert.Contains(w.AdminClaimsSync.Calls, c => c.FirebaseUid == user.FirebaseUid && c.Role == UserRole.Admin);
    Assert.Contains(w.AuditLogs, l => l.Action == "user.role_updated" && l.TargetId == user.Id.ToString());

    // Cannot ban another admin
    (await svc.BanUserAsync(admin1.Id, user.Id, new BanUserRequest("test"), default))
      .ShouldFailWith("CANNOT_BAN_ADMIN");

    // Cannot ban self
    (await svc.BanUserAsync(admin1.Id, admin1.Id, new BanUserRequest("self"), default))
      .ShouldFailWith("CANNOT_BAN_SELF");

    // Demote user back -> user (still 1 active admin remains)
    var demoted = (await svc.UpdateRoleAsync(admin1.Id, user.Id, new UpdateUserRoleRequest("user"), default)).ThrowIfFailed().Value;
    Assert.Equal("user", demoted.Role);

    // Last active admin cannot be demoted even by another actor
    (await svc.UpdateRoleAsync(Guid.NewGuid(), admin1.Id, new UpdateUserRoleRequest("user"), default))
      .ShouldFailWith("CANNOT_DEMOTE_LAST_ADMIN");

    // Ban & unban user
    var banned = (await svc.BanUserAsync(admin1.Id, user.Id, new BanUserRequest("Spam"), default)).ThrowIfFailed().Value;
    Assert.True(banned.IsBanned);
    Assert.Equal("Spam", banned.BanReason);
    Assert.Contains(w.AuditLogs, l => l.Action == "user.banned" && l.TargetId == user.Id.ToString());

    var unbanned = (await svc.UnbanUserAsync(admin1.Id, user.Id, default)).ThrowIfFailed().Value;
    Assert.False(unbanned.IsBanned);
    Assert.Contains(w.AuditLogs, l => l.Action == "user.unbanned" && l.TargetId == user.Id.ToString());
  }

  [Fact]
  public async Task AdminModeration_and_Alert_and_Dashboard_services_cover_all_admin_flows()
  {
    var w = new World();
    var admin = w.AddAdmin("Mod Admin");
    var rider = w.AddUser("Rider");

    var trip = w.AddActiveTrip(rider);
    trip.Finish(w.Clock.Now.AddHours(1)).ThrowIfFailed();
    trip.UpdateVisibility(TripVisibility.Public, "Share", null, null, w.Clock.Now.AddHours(1)).ThrowIfFailed();

    var activeTrip = w.AddActiveTrip(rider);
    var group = Make.Group(rider.Id);
    w.Groups.Add(group);

    var comment = TripComment.Create(trip.Id, rider.Id, null, "Bình luận vi phạm").ThrowIfFailed().Value;
    w.TripComments.Add(comment);

    var alert = Make.Alert(AlertType.Sos, activeTrip.Id, rider.Id);
    w.Alerts.Add(alert);

    var modSvc = w.Get<IAdminModerationService>();
    var alertSvc = w.Get<IAdminAlertService>();
    var dashSvc = w.Get<IAdminDashboardService>();
    var auditSvc = w.Get<IAdminAuditLogService>();

    // Dashboard before moderation
    var dashBefore = (await dashSvc.GetDashboardAsync(default)).ThrowIfFailed().Value;
    Assert.Equal(2, dashBefore.Counts.TotalUsers);
    Assert.Equal(1, dashBefore.Counts.AdminUsers);
    Assert.Equal(1, dashBefore.Counts.PublicTrips);
    Assert.Equal(1, dashBefore.Counts.OpenAlerts);
    Assert.Equal(1, dashBefore.Counts.CriticalOpenAlerts);
    Assert.Equal(7, dashBefore.Last7Days.Count);

    // Unpublish, soft-delete, restore trip
    var unpublished = (await modSvc.UnpublishTripAsync(admin.Id, trip.Id, "Nội dung không phù hợp", default)).ThrowIfFailed().Value;
    Assert.Equal("private", unpublished.Visibility);
    (await modSvc.DeleteTripAsync(admin.Id, trip.Id, "Vi phạm", default)).ThrowIfFailed();
    Assert.True(trip.IsDeleted);
    var restoredTrip = (await modSvc.RestoreTripAsync(admin.Id, trip.Id, default)).ThrowIfFailed().Value;
    Assert.False(restoredTrip.IsDeleted);

    // Close, delete, restore group
    var closedGroup = (await modSvc.CloseGroupAsync(admin.Id, group.Id, "Đóng khẩn", default)).ThrowIfFailed().Value;
    Assert.Equal("closed", closedGroup.Status);
    (await modSvc.DeleteGroupAsync(admin.Id, group.Id, "Vi phạm", default)).ThrowIfFailed();
    Assert.True(group.IsDeleted);
    var restoredGroup = (await modSvc.RestoreGroupAsync(admin.Id, group.Id, default)).ThrowIfFailed().Value;
    Assert.False(restoredGroup.IsDeleted);

    // Delete comment
    (await modSvc.DeleteCommentAsync(admin.Id, comment.Id, "Ngôn từ xấu", default)).ThrowIfFailed();
    Assert.True(comment.IsDeleted);

    // Resolve alert as admin
    var resolvedAlert = (await alertSvc.ResolveAlertAsync(admin.Id, alert.Id, new AdminResolveAlertRequest("resolved", "Đã liên hệ người dùng an toàn"), default)).ThrowIfFailed().Value;
    Assert.Equal("resolved", resolvedAlert.Status);
    Assert.Equal("admin", resolvedAlert.ResolvedBy);

    // Audit log trail captured every mutation
    var logs = (await auditSvc.ListAuditLogsAsync(new AdminAuditLogFilter(new AdminPageQuery(1, 50)), default)).ThrowIfFailed().Value;
    Assert.Equal(8, logs.Total);
    var firstLog = (await auditSvc.GetAuditLogAsync(logs.Items[0].Id, default)).ThrowIfFailed().Value;
    Assert.Equal(admin.Id, firstLog.ActorUserId);
  }

  [Fact]
  public void Admin_validators_reject_invalid_payloads()
  {
    var roleValidator = new UpdateUserRoleRequestValidator();
    Assert.True(roleValidator.Validate(new UpdateUserRoleRequest("admin")).IsValid);
    Assert.True(roleValidator.Validate(new UpdateUserRoleRequest("user")).IsValid);
    Assert.False(roleValidator.Validate(new UpdateUserRoleRequest("superadmin")).IsValid);

    var banValidator = new BanUserRequestValidator();
    Assert.True(banValidator.Validate(new BanUserRequest("Spam")).IsValid);
    Assert.False(banValidator.Validate(new BanUserRequest(new string('x', 501))).IsValid);

    var alertValidator = new AdminResolveAlertRequestValidator();
    Assert.True(alertValidator.Validate(new AdminResolveAlertRequest("resolved", "OK")).IsValid);
    Assert.True(alertValidator.Validate(new AdminResolveAlertRequest("cancelled", null)).IsValid);
    Assert.False(alertValidator.Validate(new AdminResolveAlertRequest("pending", null)).IsValid);
  }
}
