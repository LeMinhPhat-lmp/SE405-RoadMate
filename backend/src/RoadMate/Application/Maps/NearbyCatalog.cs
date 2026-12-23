namespace RoadMate.Application.Maps;

/// <summary>Loại tiện ích dọc đường → từ khoá tìm kiếm tiếng Việt (Goong không có API tìm theo loại POI trong bộ doc V2 hiện có).</summary>
public static class NearbyCatalog
{
  private static readonly Dictionary<string, string[]> Keywords = new(StringComparer.OrdinalIgnoreCase)
  {
    ["gas_station"] = ["trạm xăng", "cây xăng", "xăng dầu", "Petrolimex", "PVOIL"],
    ["repair"] = ["sửa xe máy", "sửa xe", "vá xe"],
    ["hospital"] = ["bệnh viện", "trung tâm y tế", "bệnh viện đa khoa"],
    ["clinic"] = ["trạm y tế"],
    ["pharmacy"] = ["nhà thuốc", "hiệu thuốc"],
    ["atm"] = ["ATM"],
    ["lodging"] = ["nhà nghỉ", "khách sạn", "homestay"],
    ["homestay"] = ["homestay"],
    ["food"] = ["quán ăn", "nhà hàng"],
    ["cafe"] = ["quán cà phê"]
  };

  public static IReadOnlyCollection<string> Types => Keywords.Keys;
  public static bool TryGetKeywords(string placeType, out string[] keyword) => Keywords.TryGetValue(placeType ?? "", out keyword!);
}
