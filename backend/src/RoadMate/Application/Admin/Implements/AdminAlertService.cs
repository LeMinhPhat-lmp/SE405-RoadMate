using System.Text.Json;
using RoadMate.Application.Abstractions.Persistence;
using RoadMate.Application.Admin.DTOs.Requests;
using RoadMate.Application.Admin.DTOs.Responses;
using RoadMate.Application.Admin.Interfaces;
using RoadMate.Domain.Admin;
using RoadMate.Domain.Alerts;
using RoadMate.Domain.Common;

namespace RoadMate.Application.Admin.Implements;

public sealed class AdminAlertService(
  IAdminModerationRepository moderationRepository,
  IAdminReadModel adminReadModel,
  IAdminAuditLogRepository auditLogRepository,
  IUnitOfWork unitOfWork,
  TimeProvider timeProvider) : IAdminAlertService
{
  public async Task<Result<PagedAdminResponse<AdminAlertSummary>>> ListAlertsAsync(
    AdminAlertFilter filter,
    CancellationToken cancellationToken = default) =>
    await adminReadModel.ListAlertsAsync(filter, cancellationToken);

  public async Task<Result<AdminAlertSummary>> GetAlertAsync(
    Guid alertId,
    CancellationToken cancellationToken = default)
  {
    var alert = await adminReadModel.GetAlertByIdAsync(alertId, cancellationToken);
    return alert is null ? Errors.AlertNotFound : alert;
  }

  public async Task<Result<AdminAlertSummary>> ResolveAlertAsync(
    Guid actorUserId,
    Guid alertId,
    AdminResolveAlertRequest request,
    CancellationToken cancellationToken = default)
  {
    if (!EnumWire.TryParse<AlertStatus>(request.Status, out var targetStatus) ||
        targetStatus is not (AlertStatus.Resolved or AlertStatus.Cancelled))
    {
      return Errors.InvalidStatus;
    }

    var alert = await moderationRepository.GetAlertAsync(alertId, cancellationToken);
    if (alert is null) return Errors.AlertNotFound;

    var closeResult = alert.Close(targetStatus, AlertResolver.Admin, timeProvider.GetUtcNow());
    if (closeResult.IsFailure) return closeResult.Error;

    var note = string.IsNullOrWhiteSpace(request.Note) ? null : request.Note.Trim();
    var audit = AdminAuditLog.Record(
      actorUserId,
      "alert.resolved",
      "alert",
      alert.Id.ToString(),
      $"Đóng cảnh báo {EnumWire.ToWire(alert.Type)} với trạng thái {EnumWire.ToWire(targetStatus)}." + (note is null ? string.Empty : $" Ghi chú: {note}"),
      JsonSerializer.Serialize(new { type = EnumWire.ToWire(alert.Type), status = EnumWire.ToWire(targetStatus), note }));
    await auditLogRepository.AddAsync(audit, cancellationToken);
    await unitOfWork.SaveChangesAsync(cancellationToken);

    var summary = await adminReadModel.GetAlertByIdAsync(alertId, cancellationToken);
    return summary is null ? Errors.AlertNotFound : summary;
  }
}
