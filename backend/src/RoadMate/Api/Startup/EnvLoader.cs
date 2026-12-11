using DotNetEnv;

namespace RoadMate.Api.Startup;

/// <summary>
/// Tìm và nạp file .env (.env.{Environment} và .env) bằng cách dò ngược từ các thư mục ứng dụng.
/// Dùng NoClobber để giữ nguyên biến môi trường đã đặt sẵn từ OS / Docker / launchSettings.
/// </summary>
public static class EnvLoader
{
  private static readonly StringComparer PathComparer =
    OperatingSystem.IsWindows() ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal;

  public static IReadOnlyList<string> LoadForProcess(string[] arguments, params string?[] startDirectories)
  {
    var loadedFiles = new List<string>();
    var seenFiles = new HashSet<string>(PathComparer);
    var searchDirectories = ResolveStartDirectories(startDirectories);
    var environmentName = ResolveEnvironmentName(arguments);

    if (!string.IsNullOrWhiteSpace(environmentName))
      TryLoadFile($".env.{environmentName}", loadedFiles, seenFiles, searchDirectories);

    TryLoadFile(".env", loadedFiles, seenFiles, searchDirectories);

    if (string.IsNullOrWhiteSpace(environmentName))
    {
      var resolvedEnvironmentName = ResolveEnvironmentName(arguments);
      if (!string.IsNullOrWhiteSpace(resolvedEnvironmentName))
        TryLoadFile($".env.{resolvedEnvironmentName}", loadedFiles, seenFiles, searchDirectories);
    }

    return loadedFiles;
  }

  public static IReadOnlyList<string> Load(string? environmentName, IEnumerable<string>? alreadyLoadedFiles = null, params string?[] startDirectories)
  {
    var seenFiles = new HashSet<string>(alreadyLoadedFiles ?? [], PathComparer);
    var loadedFiles = new List<string>();
    var searchDirectories = ResolveStartDirectories(startDirectories);

    if (!string.IsNullOrWhiteSpace(environmentName))
      TryLoadFile($".env.{environmentName}", loadedFiles, seenFiles, searchDirectories);

    TryLoadFile(".env", loadedFiles, seenFiles, searchDirectories);
    return loadedFiles;
  }

  public static string? ResolveEnvironmentName(string[] arguments)
  {
    for (var argumentIndex = 0; argumentIndex < arguments.Length; argumentIndex++)
    {
      var argument = arguments[argumentIndex];
      if (argument.Equals("--environment", StringComparison.OrdinalIgnoreCase) && argumentIndex + 1 < arguments.Length)
        return arguments[argumentIndex + 1];
      if (argument.StartsWith("--environment=", StringComparison.OrdinalIgnoreCase))
        return argument["--environment=".Length..];
    }

    return Environment.GetEnvironmentVariable("ASPNETCORE_ENVIRONMENT")
      ?? Environment.GetEnvironmentVariable("DOTNET_ENVIRONMENT");
  }

  private const int MaxUpwardLevels = 6;

  public static string? FindFileUpward(string fileName, params string?[] startDirectories)
  {
    var searchDirectories = ResolveStartDirectories(startDirectories);
    var checkedDirectories = new HashSet<string>(PathComparer);

    foreach (var startDirectory in searchDirectories)
    {
      var currentDirectory = new DirectoryInfo(startDirectory);
      for (var level = 0; level <= MaxUpwardLevels && currentDirectory is not null && currentDirectory.Parent is not null; level++)
      {
        if (checkedDirectories.Add(currentDirectory.FullName))
        {
          var candidatePath = Path.Combine(currentDirectory.FullName, fileName);
          if (File.Exists(candidatePath))
            return Path.GetFullPath(candidatePath);
        }
        currentDirectory = currentDirectory.Parent;
      }
    }

    return null;
  }

  private static void TryLoadFile(string fileName, List<string> loadedFiles, HashSet<string> seenFiles, string[] searchDirectories)
  {
    var resolvedFilePath = FindFileUpward(fileName, searchDirectories);
    if (resolvedFilePath is null || !seenFiles.Add(resolvedFilePath)) return;

    Env.NoClobber().Load(resolvedFilePath);
    loadedFiles.Add(resolvedFilePath);
  }

  private static string[] ResolveStartDirectories(string?[] startDirectories)
  {
    var candidateDirectories = startDirectories.Length > 0
      ? startDirectories
      : [Directory.GetCurrentDirectory(), AppContext.BaseDirectory];

    var resolvedDirectories = new List<string>();
    var seenDirectories = new HashSet<string>(PathComparer);
    foreach (var candidateDirectory in candidateDirectories)
    {
      if (string.IsNullOrWhiteSpace(candidateDirectory) || !Directory.Exists(candidateDirectory)) continue;
      var fullPath = Path.GetFullPath(candidateDirectory);
      if (seenDirectories.Add(fullPath)) resolvedDirectories.Add(fullPath);
    }

    return [.. resolvedDirectories];
  }
}
