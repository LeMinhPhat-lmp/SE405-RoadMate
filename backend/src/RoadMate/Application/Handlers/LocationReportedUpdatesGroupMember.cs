using RoadMate.Application.Abstractions.Messaging;
using RoadMate.Application.Abstractions.Persistence;
using RoadMate.Application.Alerts;
using RoadMate.Domain.Alerts;
using RoadMate.Domain.Events;

namespace RoadMate.Application.Handlers;

/// <summary>Keep the group's shared map current from every accepted position (set-based write, no group aggregate load).</summary>
public sealed class LocationReportedUpdatesGroupMember(IGroupMemberLocationWriter groupMemberLocationWriter) : IDomainEventHandler<LocationReported>
{
  public Task HandleAsync(LocationReported locationReportedEvent, CancellationToken cancellationToken) =>
    locationReportedEvent.GroupId is { } groupId ? groupMemberLocationWriter.UpdateAsync(groupId, locationReportedEvent.OwnerId, locationReportedEvent.Location, locationReportedEvent.Battery, locationReportedEvent.OccurredAt, cancellationToken) : Task.CompletedTask;
}
