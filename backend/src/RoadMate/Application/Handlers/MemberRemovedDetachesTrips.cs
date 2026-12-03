using RoadMate.Application.Abstractions.Messaging;
using RoadMate.Application.Abstractions.Persistence;
using RoadMate.Application.Alerts;
using RoadMate.Domain.Alerts;
using RoadMate.Domain.Events;

namespace RoadMate.Application.Handlers;

/// <summary>A member left/was removed: their trips stop referencing the group.</summary>
public sealed class MemberRemovedDetachesTrips(ITripRepository tripRepository) : IDomainEventHandler<MemberRemovedFromGroup>
{
  public async Task HandleAsync(MemberRemovedFromGroup memberRemovedEvent, CancellationToken cancellationToken)
  {
    foreach (var trip in await tripRepository.ListInGroupAsync(memberRemovedEvent.UserId, memberRemovedEvent.GroupId, cancellationToken)) trip.ForceDetachGroup();
  }
}
