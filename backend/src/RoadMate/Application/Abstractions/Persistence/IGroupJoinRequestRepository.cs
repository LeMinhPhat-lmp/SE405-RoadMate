using RoadMate.Domain.Groups;

namespace RoadMate.Application.Abstractions.Persistence;

public interface IGroupJoinRequestRepository : IGenericRepository<GroupJoinRequest>
{
  Task<GroupJoinRequest?> GetByIdAndGroupAsync(Guid requestId, Guid groupId, bool shouldTrackChanges = false, CancellationToken cancellationToken = default);
  Task<GroupJoinRequest?> GetPendingAsync(Guid groupId, Guid applicantId, CancellationToken cancellationToken = default);
  Task<GroupJoinRequest?> GetPendingTrackedAsync(Guid groupId, Guid applicantId, CancellationToken cancellationToken = default);
  Task<IReadOnlyList<GroupJoinRequest>> ListByGroupAsync(Guid groupId, JoinRequestStatus? status, CancellationToken cancellationToken = default);
  Task<IReadOnlyList<GroupJoinRequest>> ListByApplicantAsync(Guid applicantId, CancellationToken cancellationToken = default);
}
