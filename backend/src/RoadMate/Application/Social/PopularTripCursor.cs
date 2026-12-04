using System.Globalization;
using System.Text;

namespace RoadMate.Application.Social;

/// <summary>Keyset cursor for popular shared trips ordered by (LikeCount DESC, PublishedAt DESC, Id DESC).</summary>
public sealed record PopularTripCursor(int LikeCount, DateTimeOffset PublishedAt, Guid Id)
{
  public string Encode()
  {
    var rawPayload = $"{LikeCount.ToString(CultureInfo.InvariantCulture)}:{PublishedAt.ToUniversalTime().Ticks.ToString(CultureInfo.InvariantCulture)}:{Id:N}";
    return Convert.ToBase64String(Encoding.UTF8.GetBytes(rawPayload)).TrimEnd('=').Replace('+', '-').Replace('/', '_');
  }

  public static bool TryDecode(string? cursorToken, out PopularTripCursor? popularTripCursor)
  {
    if (string.IsNullOrWhiteSpace(cursorToken))
    {
      popularTripCursor = null;
      return true;
    }

    try
    {
      var base64Text = cursorToken.Trim().Replace('-', '+').Replace('_', '/');
      switch (base64Text.Length % 4)
      {
        case 2: base64Text += "=="; break;
        case 3: base64Text += "="; break;
        case 1: popularTripCursor = null; return false;
      }

      var decodedPayload = Encoding.UTF8.GetString(Convert.FromBase64String(base64Text));
      var parts = decodedPayload.Split(':');
      if (parts.Length != 3)
      {
        popularTripCursor = null;
        return false;
      }

      if (!int.TryParse(parts[0], NumberStyles.Integer, CultureInfo.InvariantCulture, out var likeCount) ||
          likeCount < 0 ||
          !long.TryParse(parts[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out var publishedTicks) ||
          publishedTicks < DateTimeOffset.MinValue.Ticks ||
          publishedTicks > DateTimeOffset.MaxValue.Ticks ||
          !Guid.TryParseExact(parts[2], "N", out var tripId))
      {
        popularTripCursor = null;
        return false;
      }

      popularTripCursor = new PopularTripCursor(likeCount, new DateTimeOffset(publishedTicks, TimeSpan.Zero), tripId);
      return true;
    }
    catch (FormatException)
    {
      popularTripCursor = null;
      return false;
    }
  }
}
