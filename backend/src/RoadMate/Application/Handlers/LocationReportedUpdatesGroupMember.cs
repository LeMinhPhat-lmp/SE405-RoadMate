using RoadMate.Application.Abstractions.Messaging;
using RoadMate.Application.Abstractions.Persistence;
using RoadMate.Application.Alerts;
using RoadMate.Domain.Alerts;
using RoadMate.Domain.Events;

namespace RoadMate.Application.Handlers;

/// <summary>Keep the group's shared map current from every accepted position after the telemetry transaction commits.</summary>
public sealed class LocationReportedUpdatesGroupMember(IGroupMemberLocationWriter groupMemberLocationWriter) : IPostCommitDomainEventHandler<LocationReported>
{
  public Task HandleAfterCommitAsync(LocationReported locationReportedEvent, CancellationToken cancellationToken) =>
    locationReportedEvent.PositionAdvanced && locationReportedEvent.GroupId is { } groupId
      ? groupMemberLocationWriter.UpdateAsync(groupId, locationReportedEvent.OwnerId, locationReportedEvent.Location, locationReportedEvent.Battery, locationReportedEvent.OccurredAt, cancellationToken)
      : Task.CompletedTask;
}
