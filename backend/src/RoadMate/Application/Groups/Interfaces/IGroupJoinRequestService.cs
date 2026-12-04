using RoadMate.Application.Groups.DTOs.Requests;
using RoadMate.Application.Groups.DTOs.Responses;
using RoadMate.Domain.Common;

namespace RoadMate.Application.Groups.Interfaces;

public interface IGroupJoinRequestService
{
  Task<Result<GroupJoinRequestResponse>> SubmitAsync(Guid applicantUserId, Guid groupId, CreateJoinRequestRequest request, CancellationToken cancellationToken);
  Task<Result<IReadOnlyList<MyJoinRequestResponse>>> ListMineAsync(Guid applicantUserId, CancellationToken cancellationToken);
  Task<Result> CancelAsync(Guid applicantUserId, Guid groupId, Guid requestId, CancellationToken cancellationToken);
  Task<Result<IReadOnlyList<GroupJoinRequestResponse>>> ListForGroupAsync(Guid leaderUserId, Guid groupId, string? status, CancellationToken cancellationToken);
  Task<Result<GroupJoinRequestResponse>> ApproveAsync(Guid leaderUserId, Guid groupId, Guid requestId, CancellationToken cancellationToken);
  Task<Result<GroupJoinRequestResponse>> RejectAsync(Guid leaderUserId, Guid groupId, Guid requestId, RejectJoinRequestRequest? request, CancellationToken cancellationToken);
}
