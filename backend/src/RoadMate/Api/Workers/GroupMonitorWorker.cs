using RoadMate.Application.Groups;
using Microsoft.Extensions.Options;
using RoadMate.Application.Groups.Interfaces;

namespace RoadMate.Api.Workers;

/// <summary>Cảnh báo tụt đoàn và dọn tin nhắn nhóm quá hạn.</summary>
public class GroupMonitorWorker(IServiceScopeFactory serviceScopeFactory, ILogger<GroupMonitorWorker> logger, IOptions<GroupOptions> groupOptions)
  : PeriodicWorker(serviceScopeFactory, logger)
{
  protected override string Name => nameof(GroupMonitorWorker);
  protected override TimeSpan Interval => TimeSpan.FromSeconds(Math.Max(5, groupOptions.Value.MonitorIntervalSeconds));
  protected override Task RunAsync(IServiceProvider serviceProvider, CancellationToken cancellationToken) =>
    serviceProvider.GetRequiredService<IGroupMonitorService>().RunOnceAsync(cancellationToken);
}
