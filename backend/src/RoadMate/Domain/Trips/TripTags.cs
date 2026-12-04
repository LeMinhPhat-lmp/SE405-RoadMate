using RoadMate.Domain.Common;
using RoadMate.Domain.Social;

namespace RoadMate.Domain.Trips;

public static class TripTags
{
  public const int MaxTagsCsvLength = 300;

  public static Result<string?> Normalize(IReadOnlyList<string>? tags)
  {
    if (tags is null || tags.Count == 0) return (string?)null;

    var normalizedTags = new List<string>();
    var seenTags = new HashSet<string>(StringComparer.Ordinal);
    foreach (var rawTag in tags)
    {
      if (string.IsNullOrWhiteSpace(rawTag)) continue;
      var cleanedTag = rawTag.Trim().Replace(",", string.Empty).ToLowerInvariant();
      if (cleanedTag.Length == 0) continue;
      if (seenTags.Add(cleanedTag)) normalizedTags.Add(cleanedTag);
    }

    if (normalizedTags.Count == 0) return (string?)null;
    var tagsCsv = string.Join(",", normalizedTags);
    return tagsCsv.Length > MaxTagsCsvLength ? TripSocialErrors.TagsTooLong : tagsCsv;
  }

  public static IReadOnlyList<string> Parse(string? tagsCsv)
  {
    if (string.IsNullOrWhiteSpace(tagsCsv)) return [];
    return tagsCsv.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
  }
}
