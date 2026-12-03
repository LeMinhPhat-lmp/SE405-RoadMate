using Microsoft.Extensions.Options;
using RoadMate.Application.Abstractions.Messaging;
using RoadMate.Application.Abstractions.Persistence;
using RoadMate.Application.Groups.Interfaces;
using RoadMate.Domain.Common;
using RoadMate.Domain.Groups;

namespace RoadMate.Application.Groups.Implements;

/// <summary>
/// Straggler = a member farther than <c>StragglerMeters</c> from the leader CONTINUOUSLY for <c>StragglerSeconds</c> while the group is riding.
/// The "since" mark is persisted on the member (<c>StragglingSince</c>), so a restart does not forget it; the notify cooldown is in memory.
/// </summary>
public class GroupMonitorService(IGroupRepository groupRepository, IGroupMessageRepository groupMessageRepository, IUnitOfWork unitOfWork, IPushNotifier pushNotifier, ICooldown cooldown,
  IOptions<GroupOptions> groupOptions, TimeProvider timeProvider, ILogger<GroupMonitorService> logger) : IGroupMonitorService
{
  public async Task RunOnceAsync(CancellationToken cancellationToken)
  {
    var currentTime = timeProvider.GetUtcNow();
    await PurgeAsync(currentTime, cancellationToken);
    foreach (var group in await groupRepository.ListRidingAsync(cancellationToken))
    {
      try { await CheckAsync(group, currentTime, cancellationToken); }
      catch (Exception exception) when (exception is not OperationCanceledException)
      {
        logger.LogError(exception, "Kiểm tra tụt đoàn của nhóm {GroupId} lỗi, bỏ qua", group.Id);
        unitOfWork.DiscardChanges();
      }
    }
  }

  private async Task PurgeAsync(DateTimeOffset currentTime, CancellationToken cancellationToken)
  {
    if (!cooldown.TryAcquire("group:purge", TimeSpan.FromHours(1))) return;
    var deletedCount = await groupMessageRepository.PurgeOlderThanAsync(currentTime.AddDays(-groupOptions.Value.MessageRetentionDays), cancellationToken);
    if (deletedCount > 0) logger.LogInformation("Đã xoá {Count} tin nhắn nhóm quá {Days} ngày", deletedCount, groupOptions.Value.MessageRetentionDays);
  }

  private async Task CheckAsync(Group group, DateTimeOffset currentTime, CancellationToken cancellationToken)
  {
    var settings = groupOptions.Value;
    var leaderMember = group.LeaderMember;
    if (!IsFresh(leaderMember, currentTime, settings)) return;
    foreach (var groupMember in group.Members.Where(member => member.UserId != group.LeaderId && IsFresh(member, currentTime, settings)))
    {
      var distanceMeters = Geo.HaversineMeters(leaderMember!.LastLat!.Value, leaderMember.LastLng!.Value, groupMember.LastLat!.Value, groupMember.LastLng!.Value);
      var stragglingSince = group.UpdateStraggling(groupMember.UserId, distanceMeters > settings.StragglerMeters, currentTime);
      if (stragglingSince is null || currentTime - stragglingSince < TimeSpan.FromSeconds(settings.StragglerSeconds)) continue;
      if (!cooldown.TryAcquire($"group:straggler:{group.Id}:{groupMember.UserId}", TimeSpan.FromMinutes(settings.NotifyCooldownMinutes))) continue;
      await NotifyAsync(group, leaderMember, groupMember, distanceMeters, cancellationToken);
    }
    await unitOfWork.SaveChangesAsync(cancellationToken);      // persists StragglingSince changes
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
