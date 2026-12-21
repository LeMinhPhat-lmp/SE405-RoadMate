using Microsoft.Extensions.Options;
using RoadMate.Application.Abstractions.Messaging;
using RoadMate.Application.Abstractions.Persistence;
using RoadMate.Application.Groups.Interfaces;
using RoadMate.Domain.Common;
using RoadMate.Domain.Groups;

namespace RoadMate.Application.Groups.Implements;

public sealed class GroupStragglerCheckService(
  IGroupRepository groupRepository,
  IUnitOfWork unitOfWork,
  IPushNotifier pushNotifier,
  ICooldown cooldown,
  IOptions<GroupOptions> groupOptions,
  ILogger<GroupStragglerCheckService> logger) : IGroupStragglerCheckService
{
  public async Task CheckAsync(Guid groupId, DateTimeOffset currentTime, CancellationToken cancellationToken)
  {
    var group = await groupRepository.GetWithMembersAsync(groupId, cancellationToken);
    if (group is null || group.Status != GroupStatus.Riding) return;

    var settings = groupOptions.Value;
    var leaderMember = group.LeaderMember;
    if (!IsFresh(leaderMember, currentTime, settings))
    {
      var anyCleared = false;
      foreach (var groupMember in group.Members.Where(member => member.UserId != group.LeaderId && member.StragglingSince.HasValue))
      {
        group.UpdateStraggling(groupMember.UserId, isBeyondRange: false, currentTime);
        anyCleared = true;
      }
      if (anyCleared) await unitOfWork.SaveChangesAsync(cancellationToken);
      return;
    }

    foreach (var groupMember in group.Members.Where(member => member.UserId != group.LeaderId))
    {
      if (!IsFresh(groupMember, currentTime, settings))
      {
        group.UpdateStraggling(groupMember.UserId, isBeyondRange: false, currentTime);
        continue;
      }

      var distanceMeters = Geo.HaversineMeters(leaderMember!.LastLat!.Value, leaderMember.LastLng!.Value, groupMember.LastLat!.Value, groupMember.LastLng!.Value);
      var stragglingSince = group.UpdateStraggling(groupMember.UserId, distanceMeters > settings.StragglerMeters, currentTime);
      if (stragglingSince is null || currentTime - stragglingSince < TimeSpan.FromSeconds(settings.StragglerSeconds)) continue;
      if (!await cooldown.TryAcquireAsync($"group:straggler:{group.Id}:{groupMember.UserId}", TimeSpan.FromMinutes(settings.NotifyCooldownMinutes), cancellationToken)) continue;
      await NotifyAsync(group, leaderMember, groupMember, distanceMeters, cancellationToken);
    }

    await unitOfWork.SaveChangesAsync(cancellationToken);
  }

  private static bool IsFresh(GroupMember? groupMember, DateTimeOffset currentTime, GroupOptions settings) =>
    groupMember is { LastLat: not null, LastLng: not null, LocationUpdatedAt: { } locationUpdatedAt } && currentTime - locationUpdatedAt <= TimeSpan.FromSeconds(settings.LocationFreshSeconds);

  private async Task NotifyAsync(Group group, GroupMember leaderMember, GroupMember groupMember, double distanceMeters, CancellationToken cancellationToken)
  {
    var distanceKilometers = distanceMeters / 1000;
    var memberName = groupMember.User?.Name ?? "Một thành viên";
    var payloadData = new Dictionary<string, string>
    {
      ["type"] = "group_straggler",
      ["groupId"] = group.Id.ToString(),
      ["memberId"] = groupMember.UserId.ToString(),
      ["distanceM"] = ((int)distanceMeters).ToString(System.Globalization.CultureInfo.InvariantCulture)
    };
    var sentNotificationCount = await pushNotifier.NotifyUsersAsync([leaderMember.UserId], new PushContent("RoadMate: có người tụt đoàn", $"{memberName} đang cách bạn khoảng {distanceKilometers:0.#} km.", payloadData), cancellationToken);
    sentNotificationCount += await pushNotifier.NotifyUsersAsync([groupMember.UserId], new PushContent("RoadMate: bạn đang tụt đoàn", $"Bạn đang cách trưởng đoàn khoảng {distanceKilometers:0.#} km, hãy bắt kịp đoàn.", payloadData), cancellationToken);
    logger.LogWarning("Nhóm {GroupId}: thành viên {MemberId} tụt đoàn {Km:0.0} km, đã push {Sent} người", group.Id, groupMember.UserId, distanceKilometers, sentNotificationCount);
  }
}
