using FirebaseAdmin;
using Google.Apis.Auth.OAuth2;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;

namespace RoadMate.Infrastructure.Firebase;

/// <summary>
/// Loads the service-account file once (shared by FCM and Storage URL signing). Never logs file contents (they contain a private key).
/// Not configured → push is log-only and media endpoints answer 503 STORAGE_NOT_CONFIGURED.
/// </summary>
public sealed class FirebaseContext
{
  public GoogleCredential? Credential { get; }
  public ServiceAccountCredential? ServiceAccount { get; }
  public bool IsConfigured => Credential is not null && ServiceAccount is not null;

  public FirebaseContext(IOptions<FirebaseOptions> firebaseOptions, ILogger<FirebaseContext> logger, IHostEnvironment? hostEnvironment = null)
  {
    var configuredPath = firebaseOptions.Value.CredentialPath;
    if (string.IsNullOrWhiteSpace(configuredPath)) return;

    var resolvedPath = ResolveCredentialPath(configuredPath, hostEnvironment?.ContentRootPath);
    if (resolvedPath is null) { logger.LogWarning("[CONFIG] Firebase:CredentialPath trỏ tới file không tồn tại: {Path}", configuredPath); return; }
    try
    {
      var googleCredential = GoogleCredential.FromFile(resolvedPath);
      ServiceAccount = googleCredential.UnderlyingCredential as ServiceAccountCredential;
      if (ServiceAccount is null) { logger.LogError("[CONFIG] File {Path} không phải service account (cần để ký URL Storage).", resolvedPath); return; }
      Credential = googleCredential;
      if (FirebaseApp.DefaultInstance is null) FirebaseApp.Create(new AppOptions { Credential = googleCredential });
    }
    catch (Exception exception)
    {
      logger.LogError("[CONFIG] Không đọc được service account tại {Path}: {Reason}", resolvedPath, exception.GetType().Name);
    }
  }

  private const int MaxUpwardLevels = 6;

  public static string? ResolveCredentialPath(string credentialPath, string? contentRootPath = null)
  {
    if (string.IsNullOrWhiteSpace(credentialPath)) return null;
    if (Path.IsPathRooted(credentialPath)) return File.Exists(credentialPath) ? Path.GetFullPath(credentialPath) : null;

    var pathComparer = OperatingSystem.IsWindows() ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal;
    var checkedDirectories = new HashSet<string>(pathComparer);

    foreach (var startDirectoryPath in new[] { contentRootPath, Directory.GetCurrentDirectory(), AppContext.BaseDirectory })
    {
      if (string.IsNullOrWhiteSpace(startDirectoryPath) || !Directory.Exists(startDirectoryPath)) continue;
      var currentDirectory = new DirectoryInfo(Path.GetFullPath(startDirectoryPath));
      for (var level = 0; level <= MaxUpwardLevels && currentDirectory is not null && currentDirectory.Parent is not null; level++)
      {
        if (checkedDirectories.Add(currentDirectory.FullName))
        {
          var candidatePath = Path.GetFullPath(Path.Combine(currentDirectory.FullName, credentialPath));
          if (File.Exists(candidatePath)) return candidatePath;
        }
        currentDirectory = currentDirectory.Parent;
      }
    }

    return null;
  }
}
