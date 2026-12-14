using Microsoft.AspNetCore.Authentication;
using Microsoft.Extensions.Caching.Memory;
using RoadMate.Application.Abstractions.Persistence;
using System.Security.Claims;

namespace RoadMate.Api.Auth;

public class UserContextClaimsTransformation(IUserRepository userRepository, IMemoryCache memoryCache) : IClaimsTransformation
{
    public async Task<ClaimsPrincipal> TransformAsync(ClaimsPrincipal principal)
    {
        if (principal.Identity?.IsAuthenticated != true || principal.HasClaim(claim => claim.Type == UserClaims.InternalId)) return principal;
        var firebaseUid = principal.FindFirstValue(UserClaims.FirebaseUid) ?? principal.FindFirstValue("sub");
        if (string.IsNullOrEmpty(firebaseUid)) return principal;

        var cacheKey = $"rm:uid:{firebaseUid}";
        if (!memoryCache.TryGetValue(cacheKey, out Guid userId))
        {
            var resolvedUserId = await userRepository.GetIdByFirebaseUidAsync(firebaseUid);
            if (resolvedUserId is null) return principal;               // chưa sync: không cache kết quả rỗng
            userId = resolvedUserId.Value;
            memoryCache.Set(cacheKey, userId, new MemoryCacheEntryOptions { AbsoluteExpirationRelativeToNow = TimeSpan.FromMinutes(10), Size = 1 });
        }
        var claimsIdentity = new ClaimsIdentity();
        claimsIdentity.AddClaim(new Claim(UserClaims.InternalId, userId.ToString()));
        principal.AddIdentity(claimsIdentity);
        return principal;
    }
}
