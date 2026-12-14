using RoadMate.Domain.Abstractions;

namespace RoadMate.Domain.Events;

public sealed record MemberJoinedGroup(Guid GroupId, Guid UserId, DateTimeOffset OccurredAt) : IDomainEvent;
