namespace RoadMate.Application.Accounts;

public sealed class AdminBootstrapOptions
{
  public const string Section = "Admin";

  public string[] BootstrapEmails { get; set; } = [];
  public string[] BootstrapFirebaseUids { get; set; } = [];
  public bool SyncFirebaseCustomClaims { get; set; } = true;

  public bool IsBootstrapAdmin(string firebaseUid, string? email)
  {
    if (!string.IsNullOrWhiteSpace(firebaseUid) &&
        BootstrapFirebaseUids.Any(uid => string.Equals(uid?.Trim(), firebaseUid.Trim(), StringComparison.OrdinalIgnoreCase)))
    {
      return true;
    }

    if (!string.IsNullOrWhiteSpace(email) &&
        BootstrapEmails.Any(configuredEmail => string.Equals(configuredEmail?.Trim(), email.Trim(), StringComparison.OrdinalIgnoreCase)))
    {
      return true;
    }

    return false;
  }
}
