namespace RoadMate.Api.Auth;

public static class UserClaims
{
  public const string FirebaseUid = "user_id";
  public const string InternalId = "rm_uid";
  public const string Role = "rm_role";
  public const string IsBanned = "rm_banned";
  public const string AdminPolicy = "AdminOnly";
}
