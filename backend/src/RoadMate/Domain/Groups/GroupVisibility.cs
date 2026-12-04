using RoadMate.Domain.Common;

namespace RoadMate.Domain.Groups;

public enum GroupVisibility
{
  [WireValue("private")] Private,
  [WireValue("public")] Public
}
