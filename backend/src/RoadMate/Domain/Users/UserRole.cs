using RoadMate.Domain.Common;

namespace RoadMate.Domain.Users;

public enum UserRole
{
  [WireValue("user")] User,
  [WireValue("admin")] Admin
}
