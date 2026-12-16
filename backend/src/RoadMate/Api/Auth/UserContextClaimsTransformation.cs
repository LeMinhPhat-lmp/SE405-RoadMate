using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.Extensions.Options;
using RoadMate.Application.Abstractions.Caching;
using RoadMate.Application.Abstractions.Persistence;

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

    var cacheKey = $"rm:uid:{firebaseUid}";
    var lookup = await cache.TryGetAsync<Guid>(cacheKey);
    Guid userId;
    if (lookup.Found && lookup.Value != Guid.Empty)
    {
      userId = lookup.Value;
    }
    else
    {
      var resolvedUserId = await userRepository.GetIdByFirebaseUidAsync(firebaseUid);
      if (resolvedUserId is null) return principal;               // chưa sync: không cache kết quả rỗng
      userId = resolvedUserId.Value;

      var ttlMinutes = cacheOptions.Value.UserContextTtlMinutes;
      if (ttlMinutes > 0)
      {
        await cache.SetAsync(cacheKey, userId, TimeSpan.FromMinutes(ttlMinutes));
      }
    }

    var claimsIdentity = new ClaimsIdentity();
    claimsIdentity.AddClaim(new Claim(UserClaims.InternalId, userId.ToString()));
    principal.AddIdentity(claimsIdentity);
    return principal;
  }
}
