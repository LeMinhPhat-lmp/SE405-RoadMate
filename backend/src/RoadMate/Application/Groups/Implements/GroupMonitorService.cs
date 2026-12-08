using Microsoft.Extensions.Options;
using RoadMate.Application.Abstractions.Messaging;
using RoadMate.Application.Abstractions.Persistence;
using RoadMate.Application.Groups.Interfaces;

namespace RoadMate.Application.Groups.Implements;

/// <summary>
/// Straggler = a member farther than <c>StragglerMeters</c> from the leader CONTINUOUSLY for <c>StragglerSeconds</c> while the group is riding.
/// Each riding group is checked in its OWN scope so an error in one group never detaches or poisons the rest.
/// </summary>
public class GroupMonitorService(
  IGroupRepository groupRepository,
  IGroupMessageRepository groupMessageRepository,
  IIsolatedExecutor isolatedExecutor,
  ICooldown cooldown,
  IOptions<GroupOptions> groupOptions,
  TimeProvider timeProvider,
  ILogger<GroupMonitorService> logger) : IGroupMonitorService
{
  public async Task RunOnceAsync(CancellationToken cancellationToken)
  {
    var currentTime = timeProvider.GetUtcNow();
    await PurgeAsync(currentTime, cancellationToken);
    foreach (var groupId in await groupRepository.ListRidingIdsAsync(cancellationToken))
    {
      try
      {
        await isolatedExecutor.RunAsync<IGroupStragglerCheckService>(
          checkService => checkService.CheckAsync(groupId, currentTime, cancellationToken),
          cancellationToken);
      }
      catch (Exception exception) when (exception is not OperationCanceledException || !cancellationToken.IsCancellationRequested)
      {
        logger.LogError(exception, "Kiểm tra tụt đoàn của nhóm {GroupId} lỗi, bỏ qua", groupId);
      }
    }
  }

  private async Task PurgeAsync(DateTimeOffset currentTime, CancellationToken cancellationToken)
  {
    if (!cooldown.TryAcquire("group:purge", TimeSpan.FromHours(1))) return;
    var deletedCount = await groupMessageRepository.PurgeOlderThanAsync(currentTime.AddDays(-groupOptions.Value.MessageRetentionDays), cancellationToken);
    if (deletedCount > 0) logger.LogInformation("Đã xoá {Count} tin nhắn nhóm quá {Days} ngày", deletedCount, groupOptions.Value.MessageRetentionDays);
  }
}
