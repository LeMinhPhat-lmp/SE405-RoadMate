using RoadMate.Application.Common;
using RoadMate.Application.Groups.DTOs.Responses;
using RoadMate.Domain.Common;
using RoadMate.Domain.Groups;

namespace RoadMate.Application.Groups.Mappers;

/// <summary>Pure mappers (also used by the read-model adapter in Infrastructure).</summary>
public static class GroupMappers
{
  /// <summary>Leader first, then by join order.</summary>
  public static List<GroupMemberResponse> ToMemberDtos(this Group group)
  {
    var leaderMember = group.Members.FirstOrDefault(groupMember => groupMember.UserId == group.LeaderId);
    return group.Members.OrderBy(groupMember => groupMember.UserId == group.LeaderId ? 0 : 1).ThenBy(groupMember => groupMember.JoinedAt).Select(groupMember => groupMember.ToDto(leaderMember)).ToList();
  }

  public static GroupMemberResponse ToDto(this GroupMember groupMember, GroupMember? leaderMember)
  {
    int? distanceMeters = leaderMember is { LastLat: not null, LastLng: not null } && groupMember.UserId != leaderMember.UserId && groupMember.LastLat is not null && groupMember.LastLng is not null
      ? (int)Math.Round(Geo.HaversineMeters(leaderMember.LastLat.Value, leaderMember.LastLng.Value, groupMember.LastLat.Value, groupMember.LastLng.Value))
      : null;
    return new(groupMember.UserId, groupMember.User?.Name ?? "", EnumWire.ToWire(groupMember.Role), groupMember.LastLat, groupMember.LastLng, groupMember.LastBattery, groupMember.LocationUpdatedAt.ToWire(), distanceMeters, groupMember.User?.AvatarUrl);
  }

  public static GroupResponse ToDto(this Group group, int maximumMembers) => new(
    group.Id,
    group.Name,
    group.Code,
    EnumWire.ToWire(group.Status),
    group.LeaderId,
    group.MeetingLat is not null && group.MeetingLng is not null ? new MeetingPointResponse(group.MeetingName, group.MeetingLat.Value, group.MeetingLng.Value) : null,
    group.DepartAt.ToWire(),
    maximumMembers,
    group.ToMemberDtos(),
    EnumWire.ToWire(group.Visibility),
    group.Description,
    group.CoverMediaPath,
    group.OriginName,
    group.OriginLat,
    group.OriginLng,
    group.DestName,
    group.DestLat,
    group.DestLng,
    group.PlannedTripId,
    EnumWire.ToWire(group.Pace),
    group.MinBikeCc,
    group.RequiresApproval,
    GroupTags.Parse(group.TagsCsv));

  public static GroupResponse ToResponse(this Group group, int maximumMembers) => group.ToDto(maximumMembers);

  public static GroupMessageResponse ToDto(this GroupMessage groupMessage) =>
    new(
      groupMessage.Id,
      groupMessage.SenderId,
      groupMessage.Sender?.Name ?? "",
      groupMessage.QuickType ?? "",
      (groupMessage.QuickType is { } quickType ? QuickMessages.Label(quickType) : null) ?? groupMessage.Text ?? "",
      groupMessage.CreatedAt);

  public static GroupMessageResponse ToResponse(this GroupMessage groupMessage) => groupMessage.ToDto();
}
