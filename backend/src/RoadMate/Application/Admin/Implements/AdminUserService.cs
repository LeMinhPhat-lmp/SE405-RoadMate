using System.Text.Json;
using RoadMate.Application.Abstractions.Caching;
using RoadMate.Application.Abstractions.Identity;
using RoadMate.Application.Abstractions.Persistence;
using RoadMate.Application.Admin.DTOs.Requests;
using RoadMate.Application.Admin.DTOs.Responses;
using RoadMate.Application.Admin.Interfaces;
using RoadMate.Domain.Admin;
using RoadMate.Domain.Common;
using RoadMate.Domain.Users;

namespace RoadMate.Application.Admin.Implements;

public sealed class AdminUserService(
  IUserRepository userRepository,
  IAdminReadModel adminReadModel,
  IAdminAuditLogRepository auditLogRepository,
  IAdminClaimsSync adminClaimsSync,
  IUnitOfWork unitOfWork,
  IAppCache cache,
  TimeProvider timeProvider) : IAdminUserService
{
  public async Task<Result<PagedAdminResponse<AdminUserSummary>>> ListUsersAsync(
    AdminUserFilter filter,
    CancellationToken cancellationToken = default) =>
    await adminReadModel.ListUsersAsync(filter, cancellationToken);

  public async Task<Result<AdminUserDetail>> GetUserDetailAsync(
    Guid targetUserId,
    CancellationToken cancellationToken = default)
  {
    var detail = await adminReadModel.GetUserDetailAsync(targetUserId, cancellationToken);
    return detail is null ? Errors.UserNotFound : detail;
  }

  public async Task<Result<AdminUserDetail>> UpdateRoleAsync(
    Guid actorUserId,
    Guid targetUserId,
    UpdateUserRoleRequest request,
    CancellationToken cancellationToken = default)
  {
    if (!EnumWire.TryParse<UserRole>(request.Role, out var targetRole))
    {
      return AdminErrors.InvalidRole;
    }

    var user = await userRepository.GetByIdAsync(targetUserId, shouldTrackChanges: true, cancellationToken);
    if (user is null) return Errors.UserNotFound;

    if (targetUserId == actorUserId && targetRole != UserRole.Admin)
    {
      return AdminErrors.CannotDemoteSelf;
    }

    if (user.IsAdmin && targetRole != UserRole.Admin)
    {
      var activeAdmins = await userRepository.CountActiveAdminsAsync(cancellationToken);
      if (activeAdmins <= 1)
      {
        return AdminErrors.CannotDemoteLastAdmin;
      }
    }

    var previousRole = user.Role;
    var changed = user.SetRole(targetRole, timeProvider.GetUtcNow());
    if (changed)
    {
      var audit = AdminAuditLog.Record(
        actorUserId,
        "user.role_updated",
        "user",
        user.Id.ToString(),
        $"Đổi vai trò của {user.Name} từ {EnumWire.ToWire(previousRole)} sang {EnumWire.ToWire(targetRole)}.",
        JsonSerializer.Serialize(new { from = EnumWire.ToWire(previousRole), to = EnumWire.ToWire(targetRole) }));
      await auditLogRepository.AddAsync(audit, cancellationToken);
      await unitOfWork.SaveChangesAsync(cancellationToken);
      await cache.RemoveAsync(UserContextCacheKeys.AuthContext(user.FirebaseUid), cancellationToken);
      await adminClaimsSync.SyncRoleAsync(user.FirebaseUid, targetRole, cancellationToken);
    }

    var detail = await adminReadModel.GetUserDetailAsync(targetUserId, cancellationToken);
    return detail is null ? Errors.UserNotFound : detail;
  }

  public async Task<Result<AdminUserDetail>> BanUserAsync(
    Guid actorUserId,
    Guid targetUserId,
    BanUserRequest request,
    CancellationToken cancellationToken = default)
  {
    if (targetUserId == actorUserId) return AdminErrors.CannotBanSelf;

    var user = await userRepository.GetByIdAsync(targetUserId, shouldTrackChanges: true, cancellationToken);
    if (user is null) return Errors.UserNotFound;
    if (user.IsAdmin) return AdminErrors.CannotBanAdmin;

    var banResult = user.Ban(actorUserId, request.Reason, timeProvider.GetUtcNow());
    if (banResult.IsFailure) return banResult.Error;

    var audit = AdminAuditLog.Record(
      actorUserId,
      "user.banned",
      "user",
      user.Id.ToString(),
      $"Khóa tài khoản {user.Name}." + (string.IsNullOrWhiteSpace(user.BanReason) ? string.Empty : $" Lý do: {user.BanReason}"),
      JsonSerializer.Serialize(new { reason = user.BanReason }));
    await auditLogRepository.AddAsync(audit, cancellationToken);
    await unitOfWork.SaveChangesAsync(cancellationToken);
    await cache.RemoveAsync(UserContextCacheKeys.AuthContext(user.FirebaseUid), cancellationToken);

    var detail = await adminReadModel.GetUserDetailAsync(targetUserId, cancellationToken);
    return detail is null ? Errors.UserNotFound : detail;
  }

  public async Task<Result<AdminUserDetail>> UnbanUserAsync(
    Guid actorUserId,
    Guid targetUserId,
    CancellationToken cancellationToken = default)
  {
    var user = await userRepository.GetByIdAsync(targetUserId, shouldTrackChanges: true, cancellationToken);
    if (user is null) return Errors.UserNotFound;

    var unbanResult = user.Unban(timeProvider.GetUtcNow());
    if (unbanResult.IsFailure) return unbanResult.Error;

    var audit = AdminAuditLog.Record(
      actorUserId,
      "user.unbanned",
      "user",
      user.Id.ToString(),
      $"Mở khóa tài khoản {user.Name}.");
    await auditLogRepository.AddAsync(audit, cancellationToken);
    await unitOfWork.SaveChangesAsync(cancellationToken);
    await cache.RemoveAsync(UserContextCacheKeys.AuthContext(user.FirebaseUid), cancellationToken);

    var detail = await adminReadModel.GetUserDetailAsync(targetUserId, cancellationToken);
    return detail is null ? Errors.UserNotFound : detail;
  }
}
