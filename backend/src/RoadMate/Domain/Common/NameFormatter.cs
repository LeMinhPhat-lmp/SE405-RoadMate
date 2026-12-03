namespace RoadMate.Domain.Common;

public static class NameFormatter
{
  /// <summary>"Nguyễn Văn An" -> "Nguyễn A." (hiển thị trên trang công khai để hạn chế lộ danh tính).</summary>
  public static string Abbreviate(string? fullName)
  {
    var nameParts = (fullName ?? "").Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
    return nameParts.Length switch
    {
      0 => "",
      1 => nameParts[0],
      _ => $"{nameParts[0]} {char.ToUpperInvariant(nameParts[^1][0])}."
    };
  }
}
