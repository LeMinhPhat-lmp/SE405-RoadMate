using System.Security.Cryptography;

namespace RoadMate.Domain.Groups;

/// <summary>6-char invite code without easily confused characters (I, O, 0, 1).</summary>
public static class GroupCode
{
  public const int Length = 6;
  private const string Alphabet = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789";

  public static string Generate() => string.Create(Length, 0, static (characterSpan, _) =>
  {
    for (var characterIndex = 0; characterIndex < characterSpan.Length; characterIndex++) characterSpan[characterIndex] = Alphabet[RandomNumberGenerator.GetInt32(Alphabet.Length)];
  });

  /// <summary>Trim + uppercase; null when the format is wrong.</summary>
  public static string? Normalize(string? rawCode)
  {
    var normalizedCode = (rawCode ?? "").Trim().ToUpperInvariant();
    return normalizedCode.Length == Length && normalizedCode.All(Alphabet.Contains) ? normalizedCode : null;
  }
}
