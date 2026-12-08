using RoadMate.Domain.Abstractions;

namespace RoadMate.Domain.Events;

/// <summary>Raised when shared group inventory items are unassigned after a member leaves or is removed.</summary>
public sealed record SharedInventoryUnassigned(Guid GroupId, Guid RemovedUserId, int UnassignedCount, DateTimeOffset OccurredAt) : IDomainEvent;
