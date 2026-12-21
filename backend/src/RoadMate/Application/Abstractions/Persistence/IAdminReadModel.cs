using RoadMate.Application.Admin.DTOs.Responses;

namespace RoadMate.Application.Abstractions.Persistence;

public interface IAdminReadModel
{
  Task<AdminDashboardResponse> GetDashboardAsync(DateTimeOffset now, CancellationToken cancellationToken = default);
  Task<PagedAdminResponse<AdminUserSummary>> ListUsersAsync(AdminUserFilter filter, CancellationToken cancellationToken = default);
  Task<AdminUserDetail?> GetUserDetailAsync(Guid userId, CancellationToken cancellationToken = default);
  Task<PagedAdminResponse<AdminTripSummary>> ListTripsAsync(AdminTripFilter filter, CancellationToken cancellationToken = default);
  Task<AdminTripSummary?> GetTripByIdAsync(Guid tripId, CancellationToken cancellationToken = default);
  Task<PagedAdminResponse<AdminGroupSummary>> ListGroupsAsync(AdminGroupFilter filter, CancellationToken cancellationToken = default);
  Task<AdminGroupSummary?> GetGroupByIdAsync(Guid groupId, CancellationToken cancellationToken = default);
  Task<PagedAdminResponse<AdminAlertSummary>> ListAlertsAsync(AdminAlertFilter filter, CancellationToken cancellationToken = default);
  Task<AdminAlertSummary?> GetAlertByIdAsync(Guid alertId, CancellationToken cancellationToken = default);
  Task<PagedAdminResponse<AdminCommentSummary>> ListCommentsAsync(AdminCommentFilter filter, CancellationToken cancellationToken = default);
  Task<PagedAdminResponse<AdminAuditLogSummary>> ListAuditLogsAsync(AdminAuditLogFilter filter, CancellationToken cancellationToken = default);
  Task<AdminAuditLogSummary?> GetAuditLogByIdAsync(Guid auditLogId, CancellationToken cancellationToken = default);
}
