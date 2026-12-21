namespace RoadMate.Application.Abstractions.Identity;

public static class UserContextCacheKeys
{
  public static string AuthContext(string firebaseUid) => $"rm:ctx:{firebaseUid}";
}
