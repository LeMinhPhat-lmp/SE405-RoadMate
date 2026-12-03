using Microsoft.EntityFrameworkCore;
using RoadMate.Application.Abstractions.Persistence;
using RoadMate.Domain.Groups;

namespace RoadMate.Infrastructure.Persistence.Repositories;

public class GroupMessageRepository(AppDbContext dbContext) : RepositoryBase<GroupMessage>(dbContext), IGroupMessageRepository
{
  public Task<int> PurgeOlderThanAsync(DateTimeOffset cutoffTime, CancellationToken cancellationToken = default) =>
    Set.Where(groupMessage => groupMessage.CreatedAt < cutoffTime).ExecuteDeleteAsync(cancellationToken);
}
