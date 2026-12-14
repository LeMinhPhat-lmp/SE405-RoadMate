using RoadMate.Application.Abstractions.Messaging;
using RoadMate.Application.Abstractions.Persistence;
using RoadMate.Domain.Events;
using RoadMate.Domain.Groups;

namespace RoadMate.Application.Handlers;

/// <summary>When a user joins a group (e.g. via invite code or instant join), auto-resolve any pending join request.</summary>
public sealed class MemberJoinedResolvesPendingJoinRequests(IGroupJoinRequestRepository joinRequestRepository) : IDomainEventHandler<MemberJoinedGroup>
{
  public async Task HandleAsync(MemberJoinedGroup domainEvent, CancellationToken cancellationToken)
  {
    var pendingRequest = await joinRequestRepository.GetPendingTrackedAsync(domainEvent.GroupId, domainEvent.UserId, cancellationToken);
    if (pendingRequest is not null && pendingRequest.Status == JoinRequestStatus.Pending)
    {
      pendingRequest.Cancel(domainEvent.UserId, domainEvent.OccurredAt);
    }
  }
}
