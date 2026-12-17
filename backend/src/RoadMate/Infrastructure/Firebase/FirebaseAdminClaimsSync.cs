using FirebaseAdmin.Auth;
using Microsoft.Extensions.Options;
using RoadMate.Application.Abstractions.Identity;
using RoadMate.Application.Accounts;
using RoadMate.Domain.Common;
using RoadMate.Domain.Users;

namespace RoadMate.Infrastructure.Firebase;

public sealed class FirebaseAdminClaimsSync(
  FirebaseContext firebaseContext,
  IOptions<AdminBootstrapOptions> adminOptions,
  ILogger<FirebaseAdminClaimsSync> logger) : IAdminClaimsSync
{
  public async Task SyncRoleAsync(string firebaseUid, UserRole role, CancellationToken cancellationToken = default)
  {
    if (!adminOptions.Value.SyncFirebaseCustomClaims || !firebaseContext.IsConfigured || string.IsNullOrWhiteSpace(firebaseUid))
    {
      return;
    }

    try
    {
      var auth = FirebaseAuth.DefaultInstance;
      if (auth is null) return;

      var userRecord = await auth.GetUserAsync(firebaseUid, cancellationToken);
      var claims = userRecord.CustomClaims is not null
        ? new Dictionary<string, object>(userRecord.CustomClaims)
        : new Dictionary<string, object>();

      var wireRole = EnumWire.ToWire(role);
      claims["role"] = wireRole;
      claims["admin"] = role == UserRole.Admin;

      await auth.SetCustomUserClaimsAsync(firebaseUid, claims, cancellationToken);
      logger.LogInformation("Đã đồng bộ Firebase custom claim role={Role} cho uid={FirebaseUid}", wireRole, firebaseUid);
    }
    catch (Exception exception)
    {
      logger.LogWarning(exception, "Không thể đồng bộ Firebase custom claims cho uid={FirebaseUid} (vai trò trong DB vẫn có hiệu lực)", firebaseUid);
    }
  }
}
