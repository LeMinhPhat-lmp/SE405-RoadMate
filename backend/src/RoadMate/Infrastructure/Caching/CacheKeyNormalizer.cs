namespace RoadMate.Infrastructure.Caching;

/// <summary>Applies the configured namespace prefix consistently to Redis cache and cooldown keys.</summary>
internal static class CacheKeyNormalizer
{
  public static string Format(string? prefix, string scope, string key)
  {
    var cleanPrefix = (prefix ?? string.Empty).Trim();
    if (cleanPrefix.Length == 0) return $"{scope}:{key}";
    return cleanPrefix.EndsWith(':') ? $"{cleanPrefix}{scope}:{key}" : $"{cleanPrefix}:{scope}:{key}";
  }
}
