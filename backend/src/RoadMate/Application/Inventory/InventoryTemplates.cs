using RoadMate.Application.Inventory.DTOs.Responses;
using RoadMate.Domain.Common;
using RoadMate.Domain.Inventory;

namespace RoadMate.Application.Inventory;

public static class InventoryTemplates
{
  private static readonly IReadOnlyList<InventoryTemplateDto> BuiltInTemplates =
  [
    new InventoryTemplateDto(
      "day_ride",
      "Chuyến đi trong ngày",
      "Trang bị cơ bản cho cung phượt ngắn trong ngày.",
      [
        Item("base_helmet", InventoryCategory.Clothing, "Mũ bảo hiểm đạt chuẩn", 1, "cái", true, "Kiểm tra kính chắn gió và dây quai trước khi đi.", 1),
        Item("base_license_docs", InventoryCategory.Documents, "GPLX, đăng ký xe và bảo hiểm", 1, "bộ", true, "Giấy tờ bản gốc hoặc VNeID đã xác thực.", 2),
        Item("base_phone_mount", InventoryCategory.Electronics, "Giá đỡ điện thoại gắn ghi-đông", 1, "bộ", true, null, 3),
        Item("base_power_bank", InventoryCategory.Electronics, "Pin sạc dự phòng", 1, "cục", true, "Dung lượng từ 10.000mAh kèm cáp sạc.", 4),
        Item("day_drinking_water", InventoryCategory.FoodWater, "Nước uống cá nhân", 2, "chai", true, null, 5),
        Item("day_light_gloves", InventoryCategory.Clothing, "Găng tay lái xe", 1, "đôi", false, null, 6)
      ]),
    new InventoryTemplateDto(
      "mountain_pass",
      "Chinh phục đèo dốc",
      "Đồ sửa xe, sơ cứu và giữ ấm cho cung đèo núi dài.",
      [
        Item("base_helmet", InventoryCategory.Clothing, "Mũ bảo hiểm fullface hoặc 3/4", 1, "cái", true, null, 1),
        Item("base_license_docs", InventoryCategory.Documents, "Giấy tờ xe và CCCD", 1, "bộ", true, null, 2),
        Item("pass_tire_patch_kit", InventoryCategory.BikeTools, "Bộ vá lốp khẩn cấp", 1, "bộ", true, "Vá dùi hoặc keo tự vá tuỳ loại lốp.", 3),
        Item("pass_portable_air_pump", InventoryCategory.BikeTools, "Bơm lốp mini di động", 1, "cái", true, "Kiểm tra sạc đầy trước chuyến đi.", 4),
        Item("pass_chain_lube", InventoryCategory.BikeTools, "Chai xịt dưỡng sên", 1, "chai", false, null, 5),
        Item("pass_thermal_jacket", InventoryCategory.Clothing, "Áo khoác gió giữ ấm", 1, "cái", true, "Nhiệt độ trên đèo thường giảm sâu.", 6),
        Item("pass_first_aid_kit", InventoryCategory.Medical, "Túi sơ cứu y tế cá nhân", 1, "bộ", true, "Băng gạc, sát khuẩn, thuốc giảm đau.", 7),
        Item("pass_headlamp", InventoryCategory.Electronics, "Đèn pin đội đầu", 1, "cái", false, "Dự phòng khi trời tối hoặc sửa xe.", 8)
      ]),
    new InventoryTemplateDto(
      "rainy_season",
      "Mùa mưa & đường trơn",
      "Trang bị chống nước, chống mờ kính và bảo vệ thiết bị điện tử.",
      [
        Item("rain_suit", InventoryCategory.RainWeather, "Áo mưa bộ chống thấm", 1, "bộ", true, "Ưu tiên loại bộ rời có phản quang.", 1),
        Item("rain_shoe_covers", InventoryCategory.RainWeather, "Bọc giày đi mưa", 1, "đôi", true, null, 2),
        Item("rain_waterproof_bag", InventoryCategory.RainWeather, "Túi chống nước điện thoại & giấy tờ", 1, "cái", true, null, 3),
        Item("rain_anti_fog", InventoryCategory.RainWeather, "Miếng dán hoặc dung dịch chống mờ kính", 1, "bộ", false, null, 4),
        Item("rain_reflective_vest", InventoryCategory.Clothing, "Áo phản quang đi mưa/sương mù", 1, "cái", true, null, 5),
        Item("rain_microfiber_cloth", InventoryCategory.Other, "Khăn lau kính mũ và yên xe", 2, "cái", false, null, 6)
      ]),
    new InventoryTemplateDto(
      "multi_day_camping",
      "Cắm trại nhiều ngày",
      "Lều trại, giữ nhiệt, sơ cứu và nguồn điện cho tour dài ngày.",
      [
        Item("camp_tent", InventoryCategory.Camping, "Lều cắm trại chống nước", 1, "bộ", true, "Kiểm tra đủ cọc và dây căng lều.", 1),
        Item("camp_sleeping_bag", InventoryCategory.Camping, "Túi ngủ và tấm cách nhiệt", 1, "bộ", true, null, 2),
        Item("camp_headlamp", InventoryCategory.Electronics, "Đèn pin / đèn lều sạc điện", 1, "cái", true, null, 3),
        Item("camp_multi_port_charger", InventoryCategory.Electronics, "Củ sạc nhiều cổng và pin dự phòng", 1, "bộ", true, null, 4),
        Item("camp_first_aid_kit", InventoryCategory.Medical, "Bộ sơ cứu và thuốc côn trùng", 1, "bộ", true, null, 5),
        Item("camp_extra_clothes", InventoryCategory.Clothing, "Quần áo thay dự phòng", 3, "bộ", true, null, 6),
        Item("camp_dry_food_water", InventoryCategory.FoodWater, "Lương khô và bình nước lớn", 2, "lít", true, null, 7),
        Item("camp_multi_tool", InventoryCategory.BikeTools, "Bộ dụng cụ đa năng sửa xe", 1, "bộ", false, null, 8)
      ])
  ];

  private static readonly Dictionary<string, InventoryTemplateDto> TemplatesByKey =
    BuiltInTemplates.ToDictionary(template => template.Key, template => template, StringComparer.OrdinalIgnoreCase);

  public static IReadOnlyList<InventoryTemplateDto> All => BuiltInTemplates;

  public static InventoryTemplateDto? FindByKey(string? templateKey)
  {
    if (string.IsNullOrWhiteSpace(templateKey)) return null;
    return TemplatesByKey.TryGetValue(templateKey.Trim(), out var matchedTemplate) ? matchedTemplate : null;
  }

  private static InventoryTemplateItemDto Item(
    string suggestionRuleKey,
    InventoryCategory category,
    string name,
    int quantity,
    string? unit,
    bool isEssential,
    string? notes,
    int sortOrder) =>
    new(
      suggestionRuleKey,
      EnumWire.ToWire(category),
      name,
      quantity,
      unit,
      isEssential,
      notes,
      sortOrder);
}
