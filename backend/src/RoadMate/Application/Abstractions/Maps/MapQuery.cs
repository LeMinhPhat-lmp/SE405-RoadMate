using System.Globalization;
using RoadMate.Application.Common;
using RoadMate.Application.Shared;

namespace RoadMate.Application.Abstractions.Maps;

/// <summary>Builder query string cho nhà cung cấp bản đồ: bỏ qua giá trị rỗng, luôn URL-encode, số theo invariant culture.</summary>
public sealed class MapQuery
{
  private readonly List<KeyValuePair<string, string>> _queryParameters = [];

  public MapQuery Add(string parameterName, string? value)
  {
    if (!string.IsNullOrWhiteSpace(value)) _queryParameters.Add(new(parameterName, value));
    return this;
  }

  public MapQuery Add(string parameterName, int value) => Add(parameterName, value.ToString(CultureInfo.InvariantCulture));
  public MapQuery Add(string parameterName, bool isEnabled) => Add(parameterName, isEnabled ? "true" : "false");

  /// <summary>Thêm khi điều kiện đúng (tham số tuỳ chọn chỉ gửi khi cần).</summary>
  public MapQuery AddIf(bool shouldInclude, string parameterName, string value) => shouldInclude ? Add(parameterName, value) : this;

  /// <summary>Toạ độ dạng "lat,lng".</summary>
  public MapQuery AddLatLng(string parameterName, double latitude, double longitude) => Add(parameterName, $"{latitude.ToCoordinate()},{longitude.ToCoordinate()}");

  /// <summary>Danh sách toạ độ "lat,lng" ngăn cách bằng <paramref name="separator"/> (Distance Matrix dùng '|').</summary>
  public MapQuery AddLatLngList(string parameterName, IEnumerable<LatLng> points, char separator) =>
    Add(parameterName, string.Join(separator, points.Select(point => $"{point.Lat.ToCoordinate()},{point.Lng.ToCoordinate()}")));

  public string Build() => string.Join("&", _queryParameters.Select(parameter => $"{Uri.EscapeDataString(parameter.Key)}={Uri.EscapeDataString(parameter.Value)}"));
}
