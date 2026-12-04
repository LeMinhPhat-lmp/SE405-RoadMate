using RoadMate.Domain.Common;

namespace RoadMate.Domain.Groups;

public enum JoinRequestStatus
{
  [WireValue("pending")] Pending,
  [WireValue("approved")] Approved,
  [WireValue("rejected")] Rejected,
  [WireValue("cancelled")] Cancelled
}
