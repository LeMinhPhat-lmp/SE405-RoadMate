using RoadMate.Domain.Groups;

namespace RoadMate.Application.Abstractions.Persistence;

public interface IGroupRepository : IGenericRepository<Group>, ISoftDeleteRepository<Group>
{
  /// <summary>Tracked, with members.</summary>
  Task<Group?> GetWithMembersAsync(Guid groupId, CancellationToken cancellationToken = default);
  Task<Group?> GetByCodeAsync(string groupCode, CancellationToken cancellationToken = default);
  Task<bool> CodeExistsAsync(string groupCode, CancellationToken cancellationToken = default);
  /// <summary>Tracked groups in status Riding with members (straggler monitor).</summary>
  Task<IReadOnlyList<Group>> ListRidingAsync(CancellationToken cancellationToken = default);
  /// <summary>IDs of groups in status Riding so each group can be checked in its own isolated scope.</summary>
  Task<IReadOnlyList<Guid>> ListRidingIdsAsync(CancellationToken cancellationToken = default);
}
