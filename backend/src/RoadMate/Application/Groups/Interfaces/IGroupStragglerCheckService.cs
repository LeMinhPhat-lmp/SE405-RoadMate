namespace RoadMate.Application.Groups.Interfaces;

/// <summary>Checks stragglers for a single riding group in its own DI scope (DbContext/change tracker).</summary>
public interface IGroupStragglerCheckService
{
  Task CheckAsync(Guid groupId, DateTimeOffset currentTime, CancellationToken cancellationToken);
}
