using System.Globalization;
using System.Text;

namespace RoadMate.Application.Common;

/// <summary>Opaque keyset cursor encoding every sort component (<see cref="SortAt"/> and unique tie-breaker <see cref="Id"/>).</summary>
public sealed record CursorPosition(DateTimeOffset SortAt, Guid Id)
{
  public string Encode()
  {
    var rawPayload = $"{SortAt.ToUniversalTime().Ticks.ToString(CultureInfo.InvariantCulture)}:{Id:N}";
    return Convert.ToBase64String(Encoding.UTF8.GetBytes(rawPayload)).TrimEnd('=').Replace('+', '-').Replace('/', '_');
  }

  public static bool TryDecode(string? cursorToken, out CursorPosition? cursorPosition)
  {
    if (string.IsNullOrWhiteSpace(cursorToken))
    {
      cursorPosition = null;
      return true;
    }

    try
    {
      var base64Text = cursorToken.Trim().Replace('-', '+').Replace('_', '/');
      switch (base64Text.Length % 4)
      {
        case 2: base64Text += "=="; break;
        case 3: base64Text += "="; break;
        case 1: cursorPosition = null; return false;
      }

      var decodedPayload = Encoding.UTF8.GetString(Convert.FromBase64String(base64Text));
      var separatorIndex = decodedPayload.IndexOf(':');
      if (separatorIndex <= 0 || separatorIndex >= decodedPayload.Length - 1)
      {
        cursorPosition = null;
        return false;
      }

      if (!long.TryParse(decodedPayload.AsSpan(0, separatorIndex), NumberStyles.Integer, CultureInfo.InvariantCulture, out var sortTicks) ||
          sortTicks < DateTimeOffset.MinValue.Ticks || sortTicks > DateTimeOffset.MaxValue.Ticks ||
          !Guid.TryParseExact(decodedPayload.AsSpan(separatorIndex + 1), "N", out var entityId))
      {
        cursorPosition = null;
        return false;
      }

      cursorPosition = new CursorPosition(new DateTimeOffset(sortTicks, TimeSpan.Zero), entityId);
      return true;
    }
    catch (FormatException)
    {
      cursorPosition = null;
      return false;
    }
  }
}
