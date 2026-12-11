using RoadMate.Application.Accounts.DTOs.Responses;
using RoadMate.Application.Abstractions.Persistence;
using RoadMate.Application.Accounts.DTOs.Requests;
using RoadMate.Application.Accounts.Interfaces;
using RoadMate.Application.Accounts.Mappers;
using RoadMate.Application.Common;
using RoadMate.Domain.Common;
using RoadMate.Domain.Users;

namespace RoadMate.Application.Accounts.Implements;

public class AuthService(IUserRepository userRepository, IEmergencyContactRepository emergencyContactRepository, IUnitOfWork unitOfWork) : IAuthService
{
  public static readonly Error EmailAlreadyInUse = Error.Conflict("EMAIL_ALREADY_IN_USE", "Email này đã được liên kết với một tài khoản khác.");

  public async Task<Result<UserResponse>> SyncAsync(TokenIdentity tokenIdentity, SyncRequest request, CancellationToken cancellationToken)
  {
    var user = await userRepository.GetByFirebaseUidAsync(tokenIdentity.FirebaseUid, cancellationToken);
    if (user is null)
    {
      user = User.Create(tokenIdentity.FirebaseUid, tokenIdentity.Email, request.Name ?? tokenIdentity.Name ?? tokenIdentity.Email?.Split('@')[0] ?? "Người dùng");
      await userRepository.AddAsync(user, cancellationToken);
    }
    user.ApplyAuthSync(null, request.FcmToken, tokenIdentity.VerifiedPhone);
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
    return user.ToResponse();
  }

  public async Task<Result<UserResponse>> GetMeAsync(Guid userId, CancellationToken cancellationToken)
  {
    var user = await userRepository.GetByIdAsync(userId, cancellationToken: cancellationToken);
    return user is null ? Errors.UserNotSynced : user.ToResponse();
  }

  public async Task<Result<UserResponse>> UpdateMeAsync(Guid userId, UpdateProfileRequest request, CancellationToken cancellationToken)
  {
    var user = await userRepository.GetByIdAsync(userId, shouldTrackChanges: true, cancellationToken);
    if (user is null) return Errors.UserNotSynced;
    var profileUpdateResult = user.UpdateProfile(request.ToUpdate());
    if (profileUpdateResult.IsFailure) return profileUpdateResult.Error;
    await unitOfWork.SaveChangesAsync(cancellationToken);
    return user.ToResponse();
  }
}
