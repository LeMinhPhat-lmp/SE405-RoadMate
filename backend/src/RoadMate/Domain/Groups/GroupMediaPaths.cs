using System.Text.RegularExpressions;

namespace RoadMate.Domain.Groups;

/// <summary>
/// Quy ước đường dẫn ảnh bìa nhóm: <c>groups/{groupId}/cover/{mediaId}{ext}</c>.
/// Chỉ chấp nhận tên file hex 32 ký tự với phần mở rộng ảnh hợp lệ, không chứa path traversal.
/// </summary>
public static class GroupMediaPaths
{
  public static string BuildCoverPath(Guid groupId, string extension) =>
    $"groups/{groupId}/cover/{Guid.NewGuid():N}{extension}";

  public static bool IsValidCoverPath(Guid groupId, string? path)
  {
    if (string.IsNullOrWhiteSpace(path)) return false;
    if (path.Contains("..", StringComparison.Ordinal) || path.Contains('\\', StringComparison.Ordinal)) return false;
    return Regex.IsMatch(
      path,
      $"^groups/{groupId}/cover/[0-9a-f]{{32}}\\.(?:jpg|png|webp)\\z",
      RegexOptions.CultureInvariant);
  }
}
