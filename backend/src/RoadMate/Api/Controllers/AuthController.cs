using RoadMate.Application.Accounts.DTOs.Responses;
using RoadMate.Api.Auth;
using System.Security.Claims;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using RoadMate.Application.Accounts.Interfaces;
using RoadMate.Application.Accounts.DTOs.Requests;

namespace RoadMate.Api.Controllers;

public class AuthController(IAuthService authService, ILogger<AuthController> logger) : ApiControllerBase
{
  /// <summary>Gọi ngay sau khi đăng nhập Firebase: tạo/cập nhật user và lưu fcmToken.</summary>
  [AllowUnsyncedUser]
  [HttpPost("auth/sync")]
  public async Task<IActionResult> Sync(SyncRequest request, CancellationToken cancellationToken) =>
    Handle(await authService.SyncAsync(
      new TokenIdentity(
        FirebaseUid,
        User.FindFirstValue("email"),
        User.FindFirstValue("name"),
        User.FindFirstValue("phone_number"),
        User.FindFirstValue("role")),
      request,
      cancellationToken));

  [HttpGet("me")]
  public async Task<IActionResult> Me(CancellationToken cancellationToken) => Handle(await authService.GetMeAsync(UserId, cancellationToken));

  [HttpPut("me/avatar")]
  [EnableRateLimiting("upload")]
  [RequestSizeLimit(3 * 1024 * 1024)] // Includes base64 and JSON overhead.
  public async Task<IActionResult> UploadAvatar(AvatarUploadRequest request, CancellationToken cancellationToken)
  {
    logger.LogInformation("Avatar upload started for {UserId} ({Bytes} bytes)", UserId, request.Png.Length);
    var result = await authService.UploadAvatarAsync(UserId, request.Png, cancellationToken);
    if (result.IsFailure) logger.LogWarning("Avatar upload failed for {UserId} ({Code})", UserId, result.Error.Code);
    return Handle(result);
  }

  [HttpPut("me")]
  public async Task<IActionResult> UpdateMe(UpdateProfileRequest request, CancellationToken cancellationToken) => Handle(await authService.UpdateMeAsync(UserId, request, cancellationToken));
}
