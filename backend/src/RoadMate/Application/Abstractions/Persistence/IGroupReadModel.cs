using RoadMate.Application.Common;
using RoadMate.Application.Groups.DTOs.Responses;

namespace RoadMate.Application.Abstractions.Persistence;

public interface IGroupReadModel
{
  Task<IReadOnlyList<GroupListItemResponse>> ListForUserAsync(Guid userId, CancellationToken cancellationToken = default);
  Task<GroupResponse?> GetAsync(Guid groupId, Guid userId, CancellationToken cancellationToken = default);
  Task<GroupSnapshotResponse?> GetSnapshotAsync(Guid groupId, Guid userId, DateTimeOffset? messagesSince, int maximumMessages, CancellationToken cancellationToken = default);
  Task<IReadOnlyList<GroupMessageResponse>> ListMessagesAsync(Guid groupId, DateTimeOffset? since, int maximumMessages, CancellationToken cancellationToken = default);
  /// <summary>No tracking, keyset-paginated by ascending (CreatedAt, Id).</summary>
  Task<CursorPage<GroupMessageResponse>> ListMessagesPageAsync(Guid groupId, CursorPosition? cursorPosition, int limit, CancellationToken cancellationToken = default);
}
