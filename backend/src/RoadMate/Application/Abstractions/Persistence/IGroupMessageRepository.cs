using RoadMate.Domain.Groups;

namespace RoadMate.Application.Abstractions.Persistence;

public interface IGroupMessageRepository : IGenericRepository<GroupMessage>
{
  Task<int> PurgeOlderThanAsync(DateTimeOffset cutoffTime, CancellationToken cancellationToken = default);
}
