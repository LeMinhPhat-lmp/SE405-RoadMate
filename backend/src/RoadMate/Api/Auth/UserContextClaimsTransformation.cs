using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.Extensions.Options;
using RoadMate.Application.Abstractions.Caching;
using RoadMate.Application.Abstractions.Identity;
using RoadMate.Application.Abstractions.Persistence;
using RoadMate.Domain.Common;

namespace RoadMate.Api.Auth;

public class UserContextClaimsTransformation(
  IUserRepository userRepository,
  IAppCache cache,
  IOptions<CacheOptions> cacheOptions) : IClaimsTransformation
{
  public async Task<ClaimsPrincipal> TransformAsync(ClaimsPrincipal principal)
  {
    if (principal.Identity?.IsAuthenticated != true || principal.HasClaim(claim => claim.Type == UserClaims.InternalId)) return principal;
    var firebaseUid = principal.FindFirstValue(UserClaims.FirebaseUid) ?? principal.FindFirstValue("sub");
    if (string.IsNullOrEmpty(firebaseUid)) return principal;

    var cacheKey = UserContextCacheKeys.AuthContext(firebaseUid);
    var lookup = await cache.TryGetAsync<UserAuthContext>(cacheKey);
    UserAuthContext userContext;
    if (lookup.Found && lookup.Value is not null && lookup.Value.Id != Guid.Empty)
    {
      userContext = lookup.Value;
    }
    else
    {
      var resolved = await userRepository.GetAuthContextByFirebaseUidAsync(firebaseUid);
      if (resolved is null) return principal;               // chưa sync: không cache kết quả rỗng
      userContext = resolved;

      var ttlMinutes = cacheOptions.Value.UserContextTtlMinutes;
      if (ttlMinutes > 0)
      {
        await cache.SetAsync(cacheKey, userContext, TimeSpan.FromMinutes(ttlMinutes));
      }
    }

    var roleWire = EnumWire.ToWire(userContext.Role);
    var claimsIdentity = new ClaimsIdentity();
    claimsIdentity.AddClaim(new Claim(UserClaims.InternalId, userContext.Id.ToString()));
    claimsIdentity.AddClaim(new Claim(UserClaims.Role, roleWire));
    claimsIdentity.AddClaim(new Claim(ClaimTypes.Role, roleWire));
    claimsIdentity.AddClaim(new Claim(UserClaims.IsBanned, userContext.IsBanned ? "true" : "false"));
    principal.AddIdentity(claimsIdentity);
    return principal;
  }
}
