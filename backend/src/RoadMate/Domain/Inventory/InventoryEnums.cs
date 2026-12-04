using RoadMate.Domain.Common;

namespace RoadMate.Domain.Inventory;

public enum InventoryScope
{
  [WireValue("personal")] Personal,
  [WireValue("shared")] Shared
}

public enum InventoryCategory
{
  [WireValue("bike_tools")] BikeTools,
  [WireValue("rain_weather")] RainWeather,
  [WireValue("medical")] Medical,
  [WireValue("camping")] Camping,
  [WireValue("electronics")] Electronics,
  [WireValue("documents")] Documents,
  [WireValue("clothing")] Clothing,
  [WireValue("food_water")] FoodWater,
  [WireValue("other")] Other
}

public enum InventoryItemStatus
{
  [WireValue("needed")] Needed,
  [WireValue("packed")] Packed,
  [WireValue("used")] Used,
  [WireValue("missing")] Missing
}
