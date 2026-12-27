using RoadMate.Application.Accounts.DTOs.Responses;
using RoadMate.Application.Accounts.DTOs.Requests;
using RoadMate.Domain.Common;

namespace RoadMate.Application.Accounts.Interfaces;

public interface IAuthService
{
  Task<Result<UserResponse>> SyncAsync(TokenIdentity tokenIdentity, SyncRequest request, CancellationToken cancellationToken);
  Task<Result<UserResponse>> GetMeAsync(Guid userId, CancellationToken cancellationToken);
  Task<Result<UserResponse>> UploadAvatarAsync(Guid userId, byte[] png, CancellationToken cancellationToken);
  Task<Result<UserResponse>> UpdateMeAsync(Guid userId, UpdateProfileRequest request, CancellationToken cancellationToken);
}
