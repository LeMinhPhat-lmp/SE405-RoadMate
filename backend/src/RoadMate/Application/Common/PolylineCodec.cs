using System.Text;

namespace RoadMate.Application.Common;

/// <summary>Encoded polyline (precision 5, chuẩn Google/Goong).</summary>
public static class PolylineCodec
{
  public static List<(double Lat, double Lng)> Decode(string encodedPolyline)
  {
    var coordinates = new List<(double Lat, double Lng)>();
    int currentIndex = 0, scaledLatitude = 0, scaledLongitude = 0;
    while (currentIndex < encodedPolyline.Length) { scaledLatitude += ReadValue(encodedPolyline, ref currentIndex); scaledLongitude += ReadValue(encodedPolyline, ref currentIndex); coordinates.Add((scaledLatitude / 1e5, scaledLongitude / 1e5)); }
    return coordinates;
  }

  public static string Encode(IEnumerable<(double Lat, double Lng)> coordinates)
  {
    var polylineBuilder = new StringBuilder(); int previousLatitude = 0, previousLongitude = 0;
    foreach (var coordinate in coordinates)
    {
      int scaledLatitude = (int)Math.Round(coordinate.Lat * 1e5), scaledLongitude = (int)Math.Round(coordinate.Lng * 1e5);
      WriteValue(scaledLatitude - previousLatitude, polylineBuilder); WriteValue(scaledLongitude - previousLongitude, polylineBuilder); previousLatitude = scaledLatitude; previousLongitude = scaledLongitude;
    }
    return polylineBuilder.ToString();
  }

  /// <summary>Đọc một giá trị (delta) có dấu từ vị trí <paramref name="currentIndex"/>, đẩy <paramref name="currentIndex"/> qua phần đã đọc.</summary>
  public static int ReadValue(string encodedPolyline, ref int currentIndex)
  {
    int bitShift = 0, decodedValue = 0, currentChunk;
    do { currentChunk = encodedPolyline[currentIndex++] - 63; decodedValue |= (currentChunk & 0x1f) << bitShift; bitShift += 5; } while (currentChunk >= 0x20);
    return (decodedValue & 1) != 0 ? ~(decodedValue >> 1) : decodedValue >> 1;
  }

  /// <summary>Ghi một giá trị (delta) có dấu vào <paramref name="polylineBuilder"/>.</summary>
  public static void WriteValue(int deltaValue, StringBuilder polylineBuilder)
  {
    deltaValue = deltaValue < 0 ? ~(deltaValue << 1) : deltaValue << 1;
    while (deltaValue >= 0x20) { polylineBuilder.Append((char)((0x20 | (deltaValue & 0x1f)) + 63)); deltaValue >>= 5; }
    polylineBuilder.Append((char)(deltaValue + 63));
  }
}
