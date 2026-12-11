using RoadMate.Domain.Abstractions;
using RoadMate.Domain.Alerts;

namespace RoadMate.Domain.Events;

public sealed record AlertRaised(Guid AlertId, Guid TripId, DateTimeOffset OccurredAt, AlertType Type = AlertType.Sos, bool IsSimulated = false) : IDomainEvent;
