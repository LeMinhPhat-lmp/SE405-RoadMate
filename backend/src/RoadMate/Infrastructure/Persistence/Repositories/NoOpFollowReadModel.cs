using RoadMate.Application.Abstractions.Persistence;

namespace RoadMate.Infrastructure.Persistence.Repositories;

public sealed class NoOpFollowReadModel : IFollowReadModel
{
  public Task<bool> IsFollowingAsync(Guid followerUserId, Guid followeeUserId, CancellationToken cancellationToken = default) =>
    Task.FromResult(false);
}
