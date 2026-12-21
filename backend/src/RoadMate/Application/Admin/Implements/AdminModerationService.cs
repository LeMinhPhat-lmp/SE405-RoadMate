using System.Text.Json;
using RoadMate.Application.Abstractions.Persistence;
using RoadMate.Application.Admin.DTOs.Responses;
using RoadMate.Application.Admin.Interfaces;
using RoadMate.Domain.Admin;
using RoadMate.Domain.Common;
using RoadMate.Domain.Groups;

namespace RoadMate.Application.Admin.Implements;

public sealed class AdminModerationService(
  IAdminModerationRepository moderationRepository,
  IAdminReadModel adminReadModel,
  IAdminAuditLogRepository auditLogRepository,
  IUnitOfWork unitOfWork,
  TimeProvider timeProvider) : IAdminModerationService
{
  public async Task<Result<PagedAdminResponse<AdminTripSummary>>> ListTripsAsync(AdminTripFilter filter, CancellationToken cancellationToken = default) =>
    await adminReadModel.ListTripsAsync(filter, cancellationToken);

  public async Task<Result<AdminTripSummary>> GetTripAsync(Guid tripId, CancellationToken cancellationToken = default)
  {
    var trip = await adminReadModel.GetTripByIdAsync(tripId, cancellationToken);
    return trip is null ? Errors.TripNotFound : trip;
  }

  public async Task<Result<AdminTripSummary>> UnpublishTripAsync(Guid actorUserId, Guid tripId, string? reason, CancellationToken cancellationToken = default)
  {
    var trip = await moderationRepository.GetTripIncludingDeletedAsync(tripId, cancellationToken);
    if (trip is null || trip.IsDeleted) return Errors.TripNotFound;

    var previousVisibility = EnumWire.ToWire(trip.Visibility);
    trip.ForceUnpublish(timeProvider.GetUtcNow());

    var audit = AdminAuditLog.Record(
      actorUserId,
      "trip.unpublished",
      "trip",
      trip.Id.ToString(),
      $"Ẩn chuyến đi \"{trip.Title}\" về chế độ riêng tư." + FormatReasonSuffix(reason),
      JsonSerializer.Serialize(new { previousVisibility, reason = NormalizeReason(reason) }));
    await auditLogRepository.AddAsync(audit, cancellationToken);
    await unitOfWork.SaveChangesAsync(cancellationToken);

    var summary = await adminReadModel.GetTripByIdAsync(tripId, cancellationToken);
    return summary is null ? Errors.TripNotFound : summary;
  }

  public async Task<Result> DeleteTripAsync(Guid actorUserId, Guid tripId, string? reason, CancellationToken cancellationToken = default)
  {
    var trip = await moderationRepository.GetTripIncludingDeletedAsync(tripId, cancellationToken);
    if (trip is null || trip.IsDeleted) return Errors.TripNotFound;

    trip.SoftDelete(actorUserId, timeProvider.GetUtcNow());
    var audit = AdminAuditLog.Record(
      actorUserId,
      "trip.deleted",
      "trip",
      trip.Id.ToString(),
      $"Xóa mềm chuyến đi \"{trip.Title}\"." + FormatReasonSuffix(reason),
      JsonSerializer.Serialize(new { reason = NormalizeReason(reason) }));
    await auditLogRepository.AddAsync(audit, cancellationToken);
    await unitOfWork.SaveChangesAsync(cancellationToken);
    return Result.Success();
  }

  public async Task<Result<AdminTripSummary>> RestoreTripAsync(Guid actorUserId, Guid tripId, CancellationToken cancellationToken = default)
  {
    var trip = await moderationRepository.GetTripIncludingDeletedAsync(tripId, cancellationToken);
    if (trip is null) return Errors.TripNotFound;
    if (!trip.IsDeleted) return AdminErrors.NotDeleted;

    trip.Restore();
    trip.Touch(timeProvider.GetUtcNow());
    var audit = AdminAuditLog.Record(
      actorUserId,
      "trip.restored",
      "trip",
      trip.Id.ToString(),
      $"Khôi phục chuyến đi \"{trip.Title}\".");
    await auditLogRepository.AddAsync(audit, cancellationToken);
    await unitOfWork.SaveChangesAsync(cancellationToken);

    var summary = await adminReadModel.GetTripByIdAsync(tripId, cancellationToken);
    return summary is null ? Errors.TripNotFound : summary;
  }

  public async Task<Result<PagedAdminResponse<AdminGroupSummary>>> ListGroupsAsync(AdminGroupFilter filter, CancellationToken cancellationToken = default) =>
    await adminReadModel.ListGroupsAsync(filter, cancellationToken);

  public async Task<Result<AdminGroupSummary>> GetGroupAsync(Guid groupId, CancellationToken cancellationToken = default)
  {
    var group = await adminReadModel.GetGroupByIdAsync(groupId, cancellationToken);
    return group is null ? GroupErrors.NotFound : group;
  }

  public async Task<Result<AdminGroupSummary>> CloseGroupAsync(Guid actorUserId, Guid groupId, string? reason, CancellationToken cancellationToken = default)
  {
    var group = await moderationRepository.GetGroupIncludingDeletedAsync(groupId, cancellationToken);
    if (group is null || group.IsDeleted) return GroupErrors.NotFound;

    group.ForceClose(timeProvider.GetUtcNow());
    var audit = AdminAuditLog.Record(
      actorUserId,
      "group.closed",
      "group",
      group.Id.ToString(),
      $"Đóng nhóm \"{group.Name}\" ({group.Code})." + FormatReasonSuffix(reason),
      JsonSerializer.Serialize(new { reason = NormalizeReason(reason) }));
    await auditLogRepository.AddAsync(audit, cancellationToken);
    await unitOfWork.SaveChangesAsync(cancellationToken);

    var summary = await adminReadModel.GetGroupByIdAsync(groupId, cancellationToken);
    return summary is null ? GroupErrors.NotFound : summary;
  }

  public async Task<Result> DeleteGroupAsync(Guid actorUserId, Guid groupId, string? reason, CancellationToken cancellationToken = default)
  {
    var group = await moderationRepository.GetGroupIncludingDeletedAsync(groupId, cancellationToken);
    if (group is null || group.IsDeleted) return GroupErrors.NotFound;

    group.SoftDelete(actorUserId, timeProvider.GetUtcNow());
    var audit = AdminAuditLog.Record(
      actorUserId,
      "group.deleted",
      "group",
      group.Id.ToString(),
      $"Xóa mềm nhóm \"{group.Name}\" ({group.Code})." + FormatReasonSuffix(reason),
      JsonSerializer.Serialize(new { reason = NormalizeReason(reason) }));
    await auditLogRepository.AddAsync(audit, cancellationToken);
    await unitOfWork.SaveChangesAsync(cancellationToken);
    return Result.Success();
  }

  public async Task<Result<AdminGroupSummary>> RestoreGroupAsync(Guid actorUserId, Guid groupId, CancellationToken cancellationToken = default)
  {
    var group = await moderationRepository.GetGroupIncludingDeletedAsync(groupId, cancellationToken);
    if (group is null) return GroupErrors.NotFound;
    if (!group.IsDeleted) return AdminErrors.NotDeleted;

    group.Restore();
    group.Touch(timeProvider.GetUtcNow());
    var audit = AdminAuditLog.Record(
      actorUserId,
      "group.restored",
      "group",
      group.Id.ToString(),
      $"Khôi phục nhóm \"{group.Name}\" ({group.Code}).");
    await auditLogRepository.AddAsync(audit, cancellationToken);
    await unitOfWork.SaveChangesAsync(cancellationToken);

    var summary = await adminReadModel.GetGroupByIdAsync(groupId, cancellationToken);
    return summary is null ? GroupErrors.NotFound : summary;
  }

  public async Task<Result<PagedAdminResponse<AdminCommentSummary>>> ListCommentsAsync(AdminCommentFilter filter, CancellationToken cancellationToken = default) =>
    await adminReadModel.ListCommentsAsync(filter, cancellationToken);

  public async Task<Result> DeleteCommentAsync(Guid actorUserId, Guid commentId, string? reason, CancellationToken cancellationToken = default)
  {
    var comment = await moderationRepository.GetCommentAsync(commentId, cancellationToken);
    if (comment is null || comment.IsDeleted) return AdminErrors.CommentNotFound;

    comment.SoftDelete(actorUserId, timeProvider.GetUtcNow());
    var audit = AdminAuditLog.Record(
      actorUserId,
      "comment.deleted",
      "comment",
      comment.Id.ToString(),
      $"Xóa bình luận thuộc chuyến đi {comment.TripId}." + FormatReasonSuffix(reason),
      JsonSerializer.Serialize(new { tripId = comment.TripId, authorId = comment.AuthorId, reason = NormalizeReason(reason) }));
    await auditLogRepository.AddAsync(audit, cancellationToken);
    await unitOfWork.SaveChangesAsync(cancellationToken);
    return Result.Success();
  }

  private static string? NormalizeReason(string? reason) => string.IsNullOrWhiteSpace(reason) ? null : reason.Trim();

  private static string FormatReasonSuffix(string? reason) =>
    string.IsNullOrWhiteSpace(reason) ? string.Empty : $" Lý do: {reason.Trim()}";
}
