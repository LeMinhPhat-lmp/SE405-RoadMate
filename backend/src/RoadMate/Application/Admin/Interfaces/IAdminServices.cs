using RoadMate.Application.Admin.DTOs.Requests;
using RoadMate.Application.Admin.DTOs.Responses;
using RoadMate.Domain.Common;

namespace RoadMate.Application.Admin.Interfaces;

public interface IAdminDashboardService
{
  Task<Result<AdminDashboardResponse>> GetDashboardAsync(CancellationToken cancellationToken = default);
}

public interface IAdminUserService
{
  Task<Result<PagedAdminResponse<AdminUserSummary>>> ListUsersAsync(AdminUserFilter filter, CancellationToken cancellationToken = default);
  Task<Result<AdminUserDetail>> GetUserDetailAsync(Guid targetUserId, CancellationToken cancellationToken = default);
  Task<Result<AdminUserDetail>> UpdateRoleAsync(Guid actorUserId, Guid targetUserId, UpdateUserRoleRequest request, CancellationToken cancellationToken = default);
  Task<Result<AdminUserDetail>> BanUserAsync(Guid actorUserId, Guid targetUserId, BanUserRequest request, CancellationToken cancellationToken = default);
  Task<Result<AdminUserDetail>> UnbanUserAsync(Guid actorUserId, Guid targetUserId, CancellationToken cancellationToken = default);
}

public interface IAdminModerationService
{
  Task<Result<PagedAdminResponse<AdminTripSummary>>> ListTripsAsync(AdminTripFilter filter, CancellationToken cancellationToken = default);
  Task<Result<AdminTripSummary>> GetTripAsync(Guid tripId, CancellationToken cancellationToken = default);
  Task<Result<AdminTripSummary>> UnpublishTripAsync(Guid actorUserId, Guid tripId, string? reason, CancellationToken cancellationToken = default);
  Task<Result> DeleteTripAsync(Guid actorUserId, Guid tripId, string? reason, CancellationToken cancellationToken = default);
  Task<Result<AdminTripSummary>> RestoreTripAsync(Guid actorUserId, Guid tripId, CancellationToken cancellationToken = default);

  Task<Result<PagedAdminResponse<AdminGroupSummary>>> ListGroupsAsync(AdminGroupFilter filter, CancellationToken cancellationToken = default);
  Task<Result<AdminGroupSummary>> GetGroupAsync(Guid groupId, CancellationToken cancellationToken = default);
  Task<Result<AdminGroupSummary>> CloseGroupAsync(Guid actorUserId, Guid groupId, string? reason, CancellationToken cancellationToken = default);
  Task<Result> DeleteGroupAsync(Guid actorUserId, Guid groupId, string? reason, CancellationToken cancellationToken = default);
  Task<Result<AdminGroupSummary>> RestoreGroupAsync(Guid actorUserId, Guid groupId, CancellationToken cancellationToken = default);

  Task<Result<PagedAdminResponse<AdminCommentSummary>>> ListCommentsAsync(AdminCommentFilter filter, CancellationToken cancellationToken = default);
  Task<Result> DeleteCommentAsync(Guid actorUserId, Guid commentId, string? reason, CancellationToken cancellationToken = default);
}

public interface IAdminAlertService
{
  Task<Result<PagedAdminResponse<AdminAlertSummary>>> ListAlertsAsync(AdminAlertFilter filter, CancellationToken cancellationToken = default);
  Task<Result<AdminAlertSummary>> GetAlertAsync(Guid alertId, CancellationToken cancellationToken = default);
  Task<Result<AdminAlertSummary>> ResolveAlertAsync(Guid actorUserId, Guid alertId, AdminResolveAlertRequest request, CancellationToken cancellationToken = default);
}

public interface IAdminAuditLogService
{
  Task<Result<PagedAdminResponse<AdminAuditLogSummary>>> ListAuditLogsAsync(AdminAuditLogFilter filter, CancellationToken cancellationToken = default);
  Task<Result<AdminAuditLogSummary>> GetAuditLogAsync(Guid auditLogId, CancellationToken cancellationToken = default);
}
