using System.Text.RegularExpressions;
using RoadMate.Domain.Common;

namespace RoadMate.Domain.ValueObjects;

/// <summary>Vietnamese phone number normalized to <c>+84</c> + 9–10 digits.</summary>
public readonly partial record struct PhoneNumber
{
  [GeneratedRegex(@"^\+84\d{9,10}$")] private static partial Regex VnPhone();

  private PhoneNumber(string value) => Value = value;
  public string Value { get; }

  /// <summary>Accepts <c>0…</c>, <c>84…</c>, <c>+84…</c>; ignores spaces, dots, dashes (any non-digit except +).</summary>
  public static Result<PhoneNumber> ParseVietnam(string? rawPhoneNumber)
  {
    var normalizedPhoneNumber = Normalize(rawPhoneNumber);
    return normalizedPhoneNumber is null ? Errors.InvalidPhone : new PhoneNumber(normalizedPhoneNumber);
  }

  /// <summary>Legacy-compatible normalization; null when invalid.</summary>
  public static string? Normalize(string? rawPhoneNumber)
  {
    if (string.IsNullOrWhiteSpace(rawPhoneNumber)) return null;
    var sanitizedPhoneNumber = new string(rawPhoneNumber.Where(character => char.IsDigit(character) || character == '+').ToArray());
    if (sanitizedPhoneNumber.StartsWith("+84", StringComparison.Ordinal)) { }
    else if (sanitizedPhoneNumber.StartsWith("84", StringComparison.Ordinal)) sanitizedPhoneNumber = "+" + sanitizedPhoneNumber;
    else if (sanitizedPhoneNumber.StartsWith('0')) sanitizedPhoneNumber = "+84" + sanitizedPhoneNumber[1..];
    else return null;
    return VnPhone().IsMatch(sanitizedPhoneNumber) ? sanitizedPhoneNumber : null;
  }

  /// <summary><c>0xxxxxxxxx</c> form (what eSMS expects).</summary>
  public string ToLocal() => "0" + Value[3..];

  public string Masked() => Mask(Value);

  /// <summary>"+84901234567" → "+84******567" (log-safe).</summary>
  public static string Mask(string? phoneNumber) =>
    string.IsNullOrEmpty(phoneNumber) ? "" : phoneNumber.Length <= 6 ? new string('*', phoneNumber.Length) : phoneNumber[..3] + new string('*', phoneNumber.Length - 6) + phoneNumber[^3..];

  public override string ToString() => Value;
}
