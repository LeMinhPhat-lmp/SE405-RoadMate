using System.Text.Json;

namespace RoadMate.Application.Common;

/// <summary>Đọc JSON của nhà cung cấp theo kiểu "an toàn": thiếu field / sai kiểu thì trả null thay vì ném exception.</summary>
public static class JsonElementExtensions
{
  /// <summary>Property con (object/array/…); null nếu e không phải object, không có property hoặc giá trị là null.</summary>
  public static JsonElement? GetOrNull(this JsonElement jsonElement, string propertyName) =>
    jsonElement.ValueKind == JsonValueKind.Object && jsonElement.TryGetProperty(propertyName, out var propertyValue) && propertyValue.ValueKind is not (JsonValueKind.Null or JsonValueKind.Undefined)
      ? propertyValue : null;

  /// <summary>Đi qua chuỗi property lồng nhau (vd: "geometry", "location"); null nếu đứt giữa chừng.</summary>
  public static JsonElement? GetPath(this JsonElement jsonElement, params string[] propertyPath)
  {
    JsonElement currentElement = jsonElement;
    foreach (var propertyName in propertyPath)
    {
      var childElement = currentElement.GetOrNull(propertyName);
      if (childElement is null) return null;
      currentElement = childElement.Value;
    }
    return currentElement;
  }

  /// <summary>Giá trị chuỗi của property; null nếu không có hoặc không phải chuỗi.</summary>
  public static string? GetStringOrNull(this JsonElement jsonElement, string propertyName) =>
    jsonElement.GetOrNull(propertyName) is { ValueKind: JsonValueKind.String } stringElement ? stringElement.GetString() : null;

  public static double? GetDoubleOrNull(this JsonElement jsonElement, string propertyName) =>
    jsonElement.GetOrNull(propertyName) is { ValueKind: JsonValueKind.Number } numberElement && numberElement.TryGetDouble(out var numberValue) ? numberValue : null;

  public static bool GetBoolOrDefault(this JsonElement jsonElement, string propertyName, bool defaultValue = false) =>
    jsonElement.GetOrNull(propertyName) is { } booleanElement && booleanElement.ValueKind is JsonValueKind.True or JsonValueKind.False ? booleanElement.GetBoolean() : defaultValue;

  /// <summary>Mảng chuỗi; rỗng nếu không có.</summary>
  public static List<string> GetStringArray(this JsonElement jsonElement, string propertyName)
  {
    var stringValues = new List<string>();
    if (jsonElement.GetOrNull(propertyName) is { ValueKind: JsonValueKind.Array } arrayElement)
      foreach (var arrayItem in arrayElement.EnumerateArray())
        if (arrayItem.ValueKind == JsonValueKind.String && arrayItem.GetString() is { } stringValue) stringValues.Add(stringValue);
    return stringValues;
  }

  /// <summary>Các phần tử của mảng property; rỗng nếu không có / không phải mảng.</summary>
  public static IEnumerable<JsonElement> GetArray(this JsonElement jsonElement, string propertyName) =>
    jsonElement.GetOrNull(propertyName) is { ValueKind: JsonValueKind.Array } arrayElement ? arrayElement.EnumerateArray() : Enumerable.Empty<JsonElement>();
}
