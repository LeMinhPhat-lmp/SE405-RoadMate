using System.Security.Claims;
using RoadMate.Application.Abstractions.Identity;

namespace RoadMate.Api.Auth;

public class HttpCurrentUser(IHttpContextAccessor httpContextAccessor) : ICurrentUser
{
  public Guid? UserId => Guid.TryParse(httpContextAccessor.HttpContext?.User.FindFirstValue(UserClaims.InternalId), out var parsedUserId) ? parsedUserId : null;
  public string? FirebaseUid => httpContextAccessor.HttpContext?.User.FindFirstValue(UserClaims.FirebaseUid) ?? httpContextAccessor.HttpContext?.User.FindFirstValue("sub");
}
