using RoadMate.Domain.Common;
using RoadMate.Api.Auth;
using RoadMate.Api.Http;
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace RoadMate.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/v1")]
public abstract class ApiControllerBase : ControllerBase
{
  /// <summary>Firebase UID (claim user_id, fallback sub). Chỉ dùng cho /auth/sync.</summary>
  protected string FirebaseUid => User.FindFirstValue(UserClaims.FirebaseUid) ?? User.FindFirstValue("sub") ?? throw new UnauthorizedAccessException();

  /// <summary>Id nội bộ (Guid) của User. SyncedUserFilter đảm bảo claim này tồn tại ở mọi endpoint cần đăng nhập (trừ /auth/sync).</summary>
  protected Guid UserId => Guid.TryParse(User.FindFirstValue(UserClaims.InternalId), out var parsedUserId) ? parsedUserId : throw new UnauthorizedAccessException();

  protected IActionResult Handle(Result result) => result.IsSuccess ? NoContent() : result.Error.ToProblem(HttpContext);
  protected IActionResult Handle<T>(Result<T> result) => result.IsSuccess ? Ok(result.Value) : result.Error.ToProblem(HttpContext);
  protected IActionResult HandleCreated<T>(Result<T> result) => result.IsSuccess ? StatusCode(StatusCodes.Status201Created, result.Value) : result.Error.ToProblem(HttpContext);
}
