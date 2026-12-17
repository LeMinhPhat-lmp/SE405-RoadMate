using RoadMate.Application.Abstractions.Persistence;
using RoadMate.Application.Admin.DTOs.Responses;
using RoadMate.Application.Admin.Interfaces;
using RoadMate.Domain.Common;

namespace RoadMate.Application.Admin.Implements;

public sealed class AdminDashboardService(IAdminReadModel adminReadModel, TimeProvider timeProvider) : IAdminDashboardService
{
  public async Task<Result<AdminDashboardResponse>> GetDashboardAsync(CancellationToken cancellationToken = default) =>
    await adminReadModel.GetDashboardAsync(timeProvider.GetUtcNow(), cancellationToken);
}

public sealed class AdminAuditLogService(IAdminReadModel adminReadModel) : IAdminAuditLogService
{
  public async Task<Result<PagedAdminResponse<AdminAuditLogSummary>>> ListAuditLogsAsync(
    AdminAuditLogFilter filter,
    CancellationToken cancellationToken = default) =>
    await adminReadModel.ListAuditLogsAsync(filter, cancellationToken);

  public async Task<Result<AdminAuditLogSummary>> GetAuditLogAsync(
    Guid auditLogId,
    CancellationToken cancellationToken = default)
  {
    var log = await adminReadModel.GetAuditLogByIdAsync(auditLogId, cancellationToken);
    return log is null ? Domain.Admin.AdminErrors.AuditLogNotFound : log;
  }
}
