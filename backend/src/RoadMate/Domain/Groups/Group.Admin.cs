using RoadMate.Domain.Common;

namespace RoadMate.Domain.Groups;

public sealed partial class Group
{
  /// <summary>Administrative moderation action: force-closes a group regardless of leader ownership.</summary>
  public Result ForceClose(DateTimeOffset occurredAt)
  {
    if (Status != GroupStatus.Closed)
    {
      Status = GroupStatus.Closed;
      Touch(occurredAt);
    }
    return Result.Success();
  }
}
