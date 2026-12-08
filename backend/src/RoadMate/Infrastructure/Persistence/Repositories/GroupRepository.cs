using Microsoft.EntityFrameworkCore;
using RoadMate.Application.Abstractions.Identity;
using RoadMate.Application.Abstractions.Persistence;
using RoadMate.Domain.Groups;

namespace RoadMate.Infrastructure.Persistence.Repositories;

public class GroupRepository(AppDbContext dbContext, ICurrentUser currentUser, TimeProvider timeProvider) : SoftDeleteRepositoryBase<Group>(dbContext, currentUser, timeProvider), IGroupRepository
{
  public Task<Group?> GetWithMembersAsync(Guid groupId, CancellationToken cancellationToken = default) =>
    Set.Include(group => group.Members).ThenInclude(groupMember => groupMember.User).AsSplitQuery().FirstOrDefaultAsync(group => group.Id == groupId, cancellationToken);

  public Task<Group?> GetByCodeAsync(string groupCode, CancellationToken cancellationToken = default) =>
    Set.Include(group => group.Members).ThenInclude(groupMember => groupMember.User).AsSplitQuery().FirstOrDefaultAsync(group => group.Code == groupCode, cancellationToken);

  public Task<bool> CodeExistsAsync(string groupCode, CancellationToken cancellationToken = default) => Set.AnyAsync(group => group.Code == groupCode, cancellationToken);

  public async Task<IReadOnlyList<Group>> ListRidingAsync(CancellationToken cancellationToken = default) =>
    await Set.Include(group => group.Members).ThenInclude(groupMember => groupMember.User).AsSplitQuery().Where(group => group.Status == GroupStatus.Riding).ToListAsync(cancellationToken);

  public async Task<IReadOnlyList<Guid>> ListRidingIdsAsync(CancellationToken cancellationToken = default) =>
    await Set.AsNoTracking().Where(group => group.Status == GroupStatus.Riding).Select(group => group.Id).ToListAsync(cancellationToken);
}
