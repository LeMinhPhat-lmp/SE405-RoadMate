using Microsoft.EntityFrameworkCore;
using RoadMate.Application.Abstractions.Persistence;
using RoadMate.Domain.Groups;

namespace RoadMate.Infrastructure.Persistence.Repositories;

public class GroupMessageRepository(AppDbContext dbContext) : RepositoryBase<GroupMessage>(dbContext), IGroupMessageRepository
{
  public Task<GroupMessage?> GetByClientIdAsync(Guid groupId, Guid senderId, string clientId, CancellationToken cancellationToken = default) =>
    Set.AsNoTracking()
      .Include(groupMessage => groupMessage.Sender)
      .Include(groupMessage => groupMessage.ReplyToMessage)
        .ThenInclude(replyTarget => replyTarget!.Sender)
      .FirstOrDefaultAsync(
        groupMessage => groupMessage.GroupId == groupId && groupMessage.SenderId == senderId && groupMessage.ClientId == clientId,
        cancellationToken);

  public Task<GroupMessage?> GetByIdAndGroupAsync(Guid messageId, Guid groupId, bool shouldTrackChanges = false, CancellationToken cancellationToken = default) =>
    Query(shouldTrackChanges)
      .Include(groupMessage => groupMessage.Sender)
      .Include(groupMessage => groupMessage.ReplyToMessage)
        .ThenInclude(replyTarget => replyTarget!.Sender)
      .FirstOrDefaultAsync(
        groupMessage => groupMessage.Id == messageId && groupMessage.GroupId == groupId,
        cancellationToken);

  public Task<int> PurgeOlderThanAsync(DateTimeOffset cutoffTime, CancellationToken cancellationToken = default) =>
    Set.Where(groupMessage => groupMessage.CreatedAt < cutoffTime).ExecuteDeleteAsync(cancellationToken);
}
