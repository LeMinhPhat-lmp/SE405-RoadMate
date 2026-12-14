using Microsoft.EntityFrameworkCore;
using RoadMate.Application.Abstractions.Persistence;
using RoadMate.Domain.Groups;

namespace RoadMate.Infrastructure.Persistence.Repositories;

public class GroupJoinRequestRepository(AppDbContext dbContext)
  : RepositoryBase<GroupJoinRequest>(dbContext), IGroupJoinRequestRepository
{
  public Task<GroupJoinRequest?> GetByIdAndGroupAsync(
    Guid requestId,
    Guid groupId,
    bool shouldTrackChanges = false,
    CancellationToken cancellationToken = default) =>
    Query(shouldTrackChanges)
      .Include(joinRequest => joinRequest.Applicant)
      .FirstOrDefaultAsync(joinRequest => joinRequest.Id == requestId && joinRequest.GroupId == groupId, cancellationToken);

  public Task<GroupJoinRequest?> GetPendingAsync(
    Guid groupId,
    Guid applicantId,
    CancellationToken cancellationToken = default) =>
    Set.AsNoTracking()
      .FirstOrDefaultAsync(
        joinRequest => joinRequest.GroupId == groupId &&
          joinRequest.ApplicantId == applicantId &&
          joinRequest.Status == JoinRequestStatus.Pending,
        cancellationToken);

  public Task<GroupJoinRequest?> GetPendingTrackedAsync(
    Guid groupId,
    Guid applicantId,
    CancellationToken cancellationToken = default) =>
    Set.FirstOrDefaultAsync(
      joinRequest => joinRequest.GroupId == groupId &&
        joinRequest.ApplicantId == applicantId &&
        joinRequest.Status == JoinRequestStatus.Pending,
      cancellationToken);

  public async Task<IReadOnlyList<GroupJoinRequest>> ListByGroupAsync(
    Guid groupId,
    JoinRequestStatus? status,
    CancellationToken cancellationToken = default)
  {
    IQueryable<GroupJoinRequest> query = Set.AsNoTracking()
      .Include(joinRequest => joinRequest.Applicant)
      .Where(joinRequest => joinRequest.GroupId == groupId);

    if (status is { } requestedStatus)
    {
      query = query.Where(joinRequest => joinRequest.Status == requestedStatus);
    }

    return await query
      .OrderByDescending(joinRequest => joinRequest.CreatedAt)
      .ThenByDescending(joinRequest => joinRequest.Id)
      .ToListAsync(cancellationToken);
  }

  public async Task<IReadOnlyList<GroupJoinRequest>> ListByApplicantAsync(
    Guid applicantId,
    CancellationToken cancellationToken = default) =>
    await Set.AsNoTracking()
      .Include(joinRequest => joinRequest.Group)
      .Where(joinRequest => joinRequest.ApplicantId == applicantId)
      .OrderByDescending(joinRequest => joinRequest.CreatedAt)
      .ThenByDescending(joinRequest => joinRequest.Id)
      .ToListAsync(cancellationToken);
}
