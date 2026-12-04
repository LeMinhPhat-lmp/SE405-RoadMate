namespace RoadMate.Application.Abstractions.Persistence;

public interface IFollowReadModel
{
  Task<bool> IsFollowingAsync(Guid followerUserId, Guid followeeUserId, CancellationToken cancellationToken = default);
}
