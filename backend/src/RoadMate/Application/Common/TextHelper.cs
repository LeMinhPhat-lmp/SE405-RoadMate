using System.Text.RegularExpressions;
using System.Text;

namespace RoadMate.Application.Common;

public static class TextHelper
{
  // Explicit table instead of string.Normalize(FormD): Alpine/"invariant globalization" images (the default for our Dockerfile) have no ICU,
  // where Normalize silently returns the text unchanged, so SMS would keep Vietnamese diacritics (Unicode SMS: shorter and costlier).
  private static readonly (string Accented, char Plain)[] Groups =
  [
    ("àáạảãâầấậẩẫăằắặẳẵ", 'a'), ("èéẹẻẽêềếệểễ", 'e'), ("ìíịỉĩ", 'i'), ("òóọỏõôồốộổỗơờớợởỡ", 'o'),
    ("ùúụủũưừứựửữ", 'u'), ("ỳýỵỷỹ", 'y'), ("đ", 'd')
  ];

  private static readonly Dictionary<char, char> Map = BuildMap();

  private static Dictionary<char, char> BuildMap()
  {
    var diacriticMap = new Dictionary<char, char>();
    foreach (var (accentedCharacters, plainCharacter) in Groups)
      foreach (var accentedCharacter in accentedCharacters)
      {
        diacriticMap[accentedCharacter] = plainCharacter;
        diacriticMap[char.ToUpperInvariant(accentedCharacter)] = char.ToUpperInvariant(plainCharacter);
      }
    return diacriticMap;
  }

  /// <summary>"Nguyễn Văn An - Đà Lạt" → "Nguyen Van An - Da Lat". Handles precomposed text and combining marks (U+0300–U+036F).</summary>
  public static string StripDiacritics(string text)
  {
    var strippedBuilder = new StringBuilder(text.Length);
    foreach (var character in text)
    {
      if (character is >= '\u0300' and <= '\u036F') continue;
      strippedBuilder.Append(Map.TryGetValue(character, out var plainCharacter) ? plainCharacter : character);
    }
    return strippedBuilder.ToString();
  }

  public static string StripHtmlTags(string htmlText) => Regex.Replace(htmlText, "<.*?>", "");
}
