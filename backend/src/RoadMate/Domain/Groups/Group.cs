using RoadMate.Domain.Abstractions;
using RoadMate.Domain.Common;
using RoadMate.Domain.Events;
using RoadMate.Domain.Users;
using RoadMate.Domain.ValueObjects;

namespace RoadMate.Domain.Groups;

public sealed partial class Group : FullAuditedEntity, IAggregateRoot
{
  public const int DefaultMaxMembers = 10;
  public const int MinAllowedMembers = 2;
  public const int MaxAllowedMembers = 20;
  public const int MaxDescriptionLength = 1000;
  public const int MaxCoverMediaPathLength = 512;
  public const int MaxPlaceNameLength = 200;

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
  public GroupVisibility Visibility { get; private set; } = GroupVisibility.Private;
  public string? Description { get; private set; }
  public string? CoverMediaPath { get; private set; }
  public string? OriginName { get; private set; }
  public double? OriginLat { get; private set; }
  public double? OriginLng { get; private set; }
  public string? DestName { get; private set; }
  public double? DestLat { get; private set; }
  public double? DestLng { get; private set; }
  public Guid? PlannedTripId { get; private set; }
  public int MaxMembers { get; private set; } = DefaultMaxMembers;
  public RidePace Pace { get; private set; } = RidePace.Moderate;
  public int? MinBikeCc { get; private set; }
  public bool RequiresApproval { get; private set; } = true;
  public string? TagsCsv { get; private set; }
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

  public Result Join(Guid userId, DateTimeOffset joinedAt) => Join(userId, joinedAt, MaxMembers);

  public Result Join(Guid userId, DateTimeOffset joinedAt, int maximumMembers)
  {
    if (IsMember(userId)) return Result.Success();
    if (Status == GroupStatus.Closed) return GroupErrors.Closed;
    if (_groupMembers.Count >= maximumMembers) return GroupErrors.Full(maximumMembers);

    _groupMembers.Add(GroupMember.Create(Id, userId, GroupRole.Member, joinedAt));
    Touch(joinedAt);
    AddEvent(new MemberJoinedGroup(Id, userId, joinedAt));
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

  private Result RemoveCore(GroupMember groupMember, DateTimeOffset occurredAt)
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

  public Result SetMeetingPoint(Guid actorUserId, string? meetingName, double meetingLatitude, double meetingLongitude, DateTimeOffset? departAt, DateTimeOffset occurredAt)
  {
    if (LeaderId != actorUserId) return GroupErrors.NotLeader;
    if (Status == GroupStatus.Closed) return GroupErrors.Closed;
    var meetingUpdateResult = ApplyMeeting(meetingName, meetingLatitude, meetingLongitude, departAt, occurredAt);
    if (meetingUpdateResult.IsSuccess) Touch(occurredAt);
    return meetingUpdateResult;
  }

  private Result ApplyMeeting(string? meetingName, double? meetingLatitude, double? meetingLongitude, DateTimeOffset? departAt, DateTimeOffset currentTime)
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

  public Result UpdateSettings(Guid actorUserId, GroupSettingsUpdate settingsUpdate, DateTimeOffset occurredAt)
  {
    if (LeaderId != actorUserId) return GroupErrors.NotLeader;
    if (Status == GroupStatus.Closed) return GroupErrors.Closed;
    if (settingsUpdate.MaxMembers is { } maxMembers && (maxMembers < MinAllowedMembers || maxMembers > MaxAllowedMembers || maxMembers < _groupMembers.Count))
      return GroupErrors.InvalidMaxMembers;
    if (settingsUpdate.MinBikeCc is { } minBikeCc && (minBikeCc <= 0 || minBikeCc > 3000)) return GroupErrors.InvalidMinBikeCc;
    if (!AreCoordinatesValid(settingsUpdate.OriginLatitude, settingsUpdate.OriginLongitude) || !AreCoordinatesValid(settingsUpdate.DestLatitude, settingsUpdate.DestLongitude))
      return Errors.InvalidLocation;
    var trimmedDescription = NormalizeOptional(settingsUpdate.Description);
    if (trimmedDescription is { Length: > MaxDescriptionLength }) return GroupErrors.DescriptionTooLong;
    var trimmedCoverPath = NormalizeOptional(settingsUpdate.CoverMediaPath);
    if (trimmedCoverPath is { Length: > MaxCoverMediaPathLength }) return GroupErrors.CoverMediaPathTooLong;
    if (trimmedCoverPath is not null && !GroupMediaPaths.IsValidCoverPath(Id, trimmedCoverPath)) return GroupErrors.InvalidCoverMediaPath;
    var trimmedOriginName = NormalizeOptional(settingsUpdate.OriginName);
    if (trimmedOriginName is { Length: > MaxPlaceNameLength }) return GroupErrors.PlaceNameTooLong;
    var trimmedDestName = NormalizeOptional(settingsUpdate.DestName);
    if (trimmedDestName is { Length: > MaxPlaceNameLength }) return GroupErrors.PlaceNameTooLong;
    if (settingsUpdate.HasTags && settingsUpdate.TagsCsv is { Length: > GroupTags.MaxTagsCsvLength }) return GroupErrors.TagsTooLong;

    if (settingsUpdate.Visibility is { } visibility) Visibility = visibility;
    if (settingsUpdate.Description is not null) Description = trimmedDescription;
    if (settingsUpdate.CoverMediaPath is not null) CoverMediaPath = trimmedCoverPath;
    if (settingsUpdate.OriginName is not null) OriginName = trimmedOriginName;
    if (settingsUpdate.OriginLatitude.HasValue) { OriginLat = settingsUpdate.OriginLatitude; OriginLng = settingsUpdate.OriginLongitude; }
    if (settingsUpdate.DestName is not null) DestName = trimmedDestName;
    if (settingsUpdate.DestLatitude.HasValue) { DestLat = settingsUpdate.DestLatitude; DestLng = settingsUpdate.DestLongitude; }
    if (settingsUpdate.PlannedTripId is { } plannedTripId) PlannedTripId = plannedTripId;
    if (settingsUpdate.MaxMembers is { } updatedMaxMembers) MaxMembers = updatedMaxMembers;
    if (settingsUpdate.Pace is { } ridePace) Pace = ridePace;
    if (settingsUpdate.MinBikeCc is { } updatedMinBikeCc) MinBikeCc = updatedMinBikeCc;
    if (settingsUpdate.RequiresApproval is { } requiresApproval) RequiresApproval = requiresApproval;
    if (settingsUpdate.HasTags) TagsCsv = settingsUpdate.TagsCsv;

    Touch(occurredAt);
    return Result.Success();
  }

  private static bool AreCoordinatesValid(double? latitude, double? longitude)
  {
    if (latitude.HasValue != longitude.HasValue) return false;
    return !latitude.HasValue || GeoPoint.Create(latitude.Value, longitude!.Value).IsSuccess;
  }

  private static string? NormalizeOptional(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

  public Result EnsureCanPostMessage(Guid senderId)
  {
    if (!IsMember(senderId)) return GroupErrors.NotFound;
    if (Status == GroupStatus.Closed) return GroupErrors.Closed;
    return Result.Success();
  }

  public Result<GroupMessage> PostQuickMessage(Guid senderId, string quickType)
  {
    if (!QuickMessages.IsValid(quickType))
      return Error.Validation("INVALID_QUICK_TYPE", "quickType phải là một trong: " + string.Join(", ", QuickMessages.All) + ".");
    var canPostResult = EnsureCanPostMessage(senderId);
    if (canPostResult.IsFailure) return canPostResult.Error;
    return GroupMessage.CreateQuick(Id, senderId, quickType);
  }
}
