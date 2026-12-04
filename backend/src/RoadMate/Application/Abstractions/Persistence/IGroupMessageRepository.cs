using RoadMate.Domain.Groups;

namespace RoadMate.Application.Abstractions.Persistence;

public interface IGroupMessageRepository : IGenericRepository<GroupMessage>
{
  Task<GroupMessage?> GetByClientIdAsync(Guid groupId, Guid senderId, string clientId, CancellationToken cancellationToken = default);
  Task<GroupMessage?> GetByIdAndGroupAsync(Guid messageId, Guid groupId, bool shouldTrackChanges = false, CancellationToken cancellationToken = default);
  Task<int> PurgeOlderThanAsync(DateTimeOffset cutoffTime, CancellationToken cancellationToken = default);
}
