using RoadMate.Domain.Abstractions;
using RoadMate.Domain.Common;
using RoadMate.Domain.Events;
using RoadMate.Domain.Users;
using RoadMate.Domain.ValueObjects;

namespace RoadMate.Domain.Groups;

public sealed class Group : FullAuditedEntity, IAggregateRoot
{
  private readonly List<GroupMember> _groupMembers = [];

  private Group() { }

  public string Name { get; private set; } = "";
  public string Code { get; private set; } = "";
  public GroupStatus Status { get; private set; }
  public Guid LeaderId { get; private set; }
  public string? MeetingName { get; private set; }
  public double? MeetingLat { get; private set; }
  public double? MeetingLng { get; private set; }
  public DateTimeOffset? DepartAt { get; private set; }
  public User? Leader { get; private set; }
  public IReadOnlyCollection<GroupMember> Members => _groupMembers.AsReadOnly();

  public bool IsMember(Guid userId) => _groupMembers.Any(groupMember => groupMember.UserId == userId);
  public GroupMember? MemberOf(Guid userId) => _groupMembers.FirstOrDefault(groupMember => groupMember.UserId == userId);
  public GroupMember? LeaderMember => MemberOf(LeaderId);

  public static Result<Group> Create(Guid leaderId, string name, string? meetingName, double? meetingLatitude, double? meetingLongitude, DateTimeOffset? departAt, string groupCode, DateTimeOffset createdAt)
  {
    var group = new Group
    {
      Id = Guid.NewGuid(),
      Code = groupCode,
      LeaderId = leaderId,
      Name = name.Trim(),
      Status = GroupStatus.Open
    };
    var meetingUpdateResult = group.ApplyMeeting(meetingName, meetingLatitude, meetingLongitude, departAt, createdAt);
    if (meetingUpdateResult.IsFailure) return meetingUpdateResult.Error;

    group._groupMembers.Add(GroupMember.Create(group.Id, leaderId, GroupRole.Leader, createdAt));
    return group;
  }

  public Result Join(Guid userId, DateTimeOffset joinedAt, int maximumMembers)
  {
    if (IsMember(userId)) return Result.Success();
    if (Status == GroupStatus.Closed) return GroupErrors.Closed;
    if (_groupMembers.Count >= maximumMembers) return GroupErrors.Full(maximumMembers);

    _groupMembers.Add(GroupMember.Create(Id, userId, GroupRole.Member, joinedAt));
    Touch(joinedAt);
    return Result.Success();
  }

  public Result Leave(Guid userId, DateTimeOffset occurredAt)
  {
    var groupMember = MemberOf(userId);
    if (groupMember is null) return GroupErrors.MemberNotFound;
    return RemoveCore(groupMember, occurredAt);
  }

  public Result RemoveMember(Guid actorUserId, Guid targetUserId, DateTimeOffset occurredAt)
  {
    if (LeaderId != actorUserId) return GroupErrors.NotLeader;
    if (targetUserId == actorUserId) return GroupErrors.CannotRemoveSelf;
    var groupMember = MemberOf(targetUserId);
    if (groupMember is null) return GroupErrors.MemberNotFound;
    return RemoveCore(groupMember, occurredAt);
  }

  public Result RemoveCore(GroupMember groupMember, DateTimeOffset occurredAt)
  {
    _groupMembers.Remove(groupMember);
    var remainingMembers = _groupMembers.OrderBy(member => member.JoinedAt).ToList();
    if (remainingMembers.Count == 0)
    {
      Status = GroupStatus.Closed;
    }
    else if (groupMember.UserId == LeaderId)
    {
      LeaderId = remainingMembers[0].UserId;
      remainingMembers[0].Role = GroupRole.Leader;
    }
    Touch(occurredAt);
    AddEvent(new MemberRemovedFromGroup(Id, groupMember.UserId, occurredAt));
    return Result.Success();
  }

  public Result Start(Guid actorUserId, DateTimeOffset occurredAt)
  {
    if (LeaderId != actorUserId) return GroupErrors.NotLeader;
    if (Status == GroupStatus.Closed) return GroupErrors.Closed;
    if (Status != GroupStatus.Riding)
    {
      Status = GroupStatus.Riding;
      Touch(occurredAt);
    }
    return Result.Success();
  }

  public Result Close(Guid actorUserId, DateTimeOffset occurredAt)
  {
    if (LeaderId != actorUserId) return GroupErrors.NotLeader;
    if (Status != GroupStatus.Closed)
    {
      Status = GroupStatus.Closed;
      Touch(occurredAt);
    }
    return Result.Success();
  }

  public Result RegenerateCode(Guid actorUserId, string newGroupCode, DateTimeOffset occurredAt)
  {
    if (LeaderId != actorUserId) return GroupErrors.NotLeader;
    if (Status == GroupStatus.Closed) return GroupErrors.Closed;
    Code = newGroupCode;
    Touch(occurredAt);
    return Result.Success();
  }

  public Result SetMeetingPoint(Guid actorUserId, string meetingName, double meetingLatitude, double meetingLongitude, DateTimeOffset? departAt, DateTimeOffset occurredAt)
  {
    if (LeaderId != actorUserId) return GroupErrors.NotLeader;
    if (Status == GroupStatus.Closed) return GroupErrors.Closed;
    var meetingUpdateResult = ApplyMeeting(meetingName, meetingLatitude, meetingLongitude, departAt, occurredAt);
    if (meetingUpdateResult.IsSuccess) Touch(occurredAt);
    return meetingUpdateResult;
  }

  public Result ApplyMeeting(string? meetingName, double? meetingLatitude, double? meetingLongitude, DateTimeOffset? departAt, DateTimeOffset currentTime)
  {
    if (meetingLatitude.HasValue != meetingLongitude.HasValue) return Errors.InvalidLocation;
    if (meetingLatitude.HasValue && GeoPoint.Create(meetingLatitude.Value, meetingLongitude!.Value).IsFailure) return Errors.InvalidLocation;
    if (departAt.HasValue && departAt.Value <= currentTime) return GroupErrors.InvalidDepartTime;

    MeetingName = meetingName != null ? meetingName.Trim() : null;
    MeetingLat = meetingLatitude;
    MeetingLng = meetingLongitude;
    DepartAt = departAt;
    return Result.Success();
  }

  public Result ReportMemberLocation(Guid userId, GeoPoint location, int? batteryLevel, DateTimeOffset reportedAt)
  {
    var groupMember = MemberOf(userId);
    if (groupMember is null) return GroupErrors.NotFound;
    groupMember.Report(location, batteryLevel, reportedAt);
    return Result.Success();
  }

  public DateTimeOffset? UpdateStraggling(Guid memberUserId, bool isBeyondRange, DateTimeOffset currentTime)
  {
    var groupMember = MemberOf(memberUserId);
    if (groupMember is null) return null;
    if (!isBeyondRange)
    {
      groupMember.StragglingSince = null;
    }
    else if (!groupMember.StragglingSince.HasValue)
    {
      groupMember.StragglingSince = currentTime;
    }
    return groupMember.StragglingSince;
  }

  public Result<GroupMessage> PostQuickMessage(Guid senderId, string quickType)
  {
    if (!QuickMessages.IsValid(quickType))
    {
      return Error.Validation("INVALID_QUICK_TYPE", "quickType phải là một trong: " + string.Join(", ", QuickMessages.All) + ".");
    }
    if (!IsMember(senderId)) return GroupErrors.NotFound;
    if (Status == GroupStatus.Closed) return GroupErrors.Closed;
    return GroupMessage.CreateQuick(Id, senderId, quickType);
  }
}
