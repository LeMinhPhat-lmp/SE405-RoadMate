using Microsoft.Extensions.Options;
using RoadMate.Application.Abstractions.Storage;
using RoadMate.Application.Abstractions.Caching;
using RoadMate.Application.Abstractions.Identity;
using RoadMate.Application.Accounts.DTOs.Responses;
using RoadMate.Application.Abstractions.Persistence;
using RoadMate.Application.Accounts.DTOs.Requests;
using RoadMate.Application.Accounts.Interfaces;
using RoadMate.Application.Accounts.Mappers;
using RoadMate.Application.Common;
using RoadMate.Domain.Admin;
using RoadMate.Domain.Common;
using RoadMate.Domain.Users;

namespace RoadMate.Application.Accounts.Implements;

public class AuthService(
  IMediaStorage storage,
  IUserRepository userRepository,
  IEmergencyContactRepository emergencyContactRepository,
  IUnitOfWork unitOfWork,
  IAdminClaimsSync adminClaimsSync,
  IAppCache cache,
  TimeProvider timeProvider,
  IOptions<AdminBootstrapOptions> adminBootstrapOptions) : IAuthService
{
  public static readonly Error EmailAlreadyInUse = Error.Conflict("EMAIL_ALREADY_IN_USE", "Email này đã được liên kết với một tài khoản khác.");

  public async Task<Result<UserResponse>> SyncAsync(TokenIdentity tokenIdentity, SyncRequest request, CancellationToken cancellationToken)
  {
    var user = await userRepository.GetByFirebaseUidAsync(tokenIdentity.FirebaseUid, cancellationToken);
    var isNewUser = user is null;
    if (user is null)
    {
      user = User.Create(tokenIdentity.FirebaseUid, tokenIdentity.Email, request.Name ?? tokenIdentity.Name ?? tokenIdentity.Email?.Split('@')[0] ?? "Người dùng");
      await userRepository.AddAsync(user, cancellationToken);
    }

    if (user.IsBanned)
    {
      return AdminErrors.UserBanned;
    }

    user.ApplyAuthSync(null, request.FcmToken, tokenIdentity.VerifiedPhone);

    var shouldPromoteAdmin = !user.IsAdmin &&
      (adminBootstrapOptions.Value.IsBootstrapAdmin(tokenIdentity.FirebaseUid, tokenIdentity.Email ?? user.Email) ||
       string.Equals(tokenIdentity.ClaimRole?.Trim(), EnumWire.ToWire(UserRole.Admin), StringComparison.OrdinalIgnoreCase));
    var rolePromoted = shouldPromoteAdmin && user.SetRole(UserRole.Admin, timeProvider.GetUtcNow());

    try
    {
      if (!string.IsNullOrWhiteSpace(tokenIdentity.VerifiedPhone)) await emergencyContactRepository.LinkByPhoneAsync(tokenIdentity.VerifiedPhone, user.Id, cancellationToken);
      await unitOfWork.SaveChangesAsync(cancellationToken);
    }
    catch (UniqueViolationException)
    {
      // Either two first-time syncs raced on FirebaseUid, or the email belongs to another account.
      unitOfWork.DiscardChanges();
      var existingUser = await userRepository.GetByFirebaseUidAsync(tokenIdentity.FirebaseUid, cancellationToken);
      return existingUser is null ? EmailAlreadyInUse : existingUser.ToResponse();
    }

    if (isNewUser || rolePromoted)
    {
      await cache.RemoveAsync(UserContextCacheKeys.AuthContext(user.FirebaseUid), cancellationToken);
    }
    if (rolePromoted)
    {
      await adminClaimsSync.SyncRoleAsync(user.FirebaseUid, user.Role, cancellationToken);
    }

    return user.ToResponse();
  }

  public async Task<Result<UserResponse>> GetMeAsync(Guid userId, CancellationToken cancellationToken)
  {
    var user = await userRepository.GetByIdAsync(userId, cancellationToken: cancellationToken);
    return user is null ? Errors.UserNotSynced : user.ToResponse();
  }

  public async Task<Result<UserResponse>> UploadAvatarAsync(Guid userId, byte[] png, CancellationToken cancellationToken)
  {
    var upload = await storage.UploadAvatarAsync(userId, png, cancellationToken);
    if (upload.IsFailure) return upload.Error;

    var request = new UpdateProfileRequest(Name: null, AvatarUrl: upload.Value, BloodType: null, MedicalNotes: null,
      VehicleType: null, PlateNumber: null, IdleMinutes: null, CrashSensitivity: null, Language: null, Theme: null, FcmToken: null);
    var result = await UpdateMeAsync(userId, request, cancellationToken);
    // A thrown commit error can have an ambiguous outcome. Only discard a known rejected upload.
    if (result.IsFailure) await RemoveOldPhotoAsync(userId, upload.Value);
    return result;
  }

  private async Task RemoveOldPhotoAsync(Guid userId, string url)
  {
    using var cleanup = new CancellationTokenSource(TimeSpan.FromSeconds(2));
    try { await storage.DeleteAvatarAsync(userId, url, cleanup.Token); }
    catch (OperationCanceledException) when (cleanup.IsCancellationRequested) { }
  }

  public async Task<Result<UserResponse>> UpdateMeAsync(Guid userId, UpdateProfileRequest request, CancellationToken cancellationToken)
  {
    var user = await userRepository.GetByIdAsync(userId, shouldTrackChanges: true, cancellationToken);
    if (user is null) return Errors.UserNotSynced;
    var previous = user.AvatarUrl;
    var profileUpdateResult = user.UpdateProfile(request.ToUpdate());
    if (profileUpdateResult.IsFailure) return profileUpdateResult.Error;
    await unitOfWork.SaveChangesAsync(cancellationToken);
    if (previous is not null && previous != user.AvatarUrl &&
        previous.Split('?')[0] != user.AvatarUrl?.Split('?')[0])
    {
      await RemoveOldPhotoAsync(userId, previous);
    }
    return user.ToResponse();
  }
}
