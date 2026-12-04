using RoadMate.Domain.Common;

namespace RoadMate.Domain.Groups;

public enum GroupMessageType
{
  [WireValue("quick")] Quick,
  [WireValue("text")] Text,
  [WireValue("image")] Image,
  [WireValue("location")] Location
}
