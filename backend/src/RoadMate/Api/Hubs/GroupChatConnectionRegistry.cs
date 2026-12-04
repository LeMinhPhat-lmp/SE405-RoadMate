namespace RoadMate.Api.Hubs;

/// <summary>Thread-safe tracker mapping SignalR connection IDs to joined group memberships and typing timestamps.</summary>
public sealed class GroupChatConnectionRegistry
{
  private sealed class ConnectionState(Guid userId)
  {
    public Guid UserId { get; } = userId;
    public HashSet<Guid> JoinedGroupIds { get; } = [];
    public Dictionary<Guid, DateTimeOffset> TypingTimestamps { get; } = [];
  }

  private readonly Lock _syncLock = new();
  private readonly Dictionary<string, ConnectionState> _connectionsById = [];
  private readonly Dictionary<(Guid GroupId, Guid UserId), HashSet<string>> _connectionIdsByGroupUser = [];

  public void RegisterJoin(string connectionId, Guid userId, Guid groupId)
  {
    lock (_syncLock)
    {
      if (!_connectionsById.TryGetValue(connectionId, out var connectionState))
      {
        connectionState = new ConnectionState(userId);
        _connectionsById[connectionId] = connectionState;
      }

      connectionState.JoinedGroupIds.Add(groupId);

      var groupUserKey = (groupId, userId);
      if (!_connectionIdsByGroupUser.TryGetValue(groupUserKey, out var connectionIds))
      {
        connectionIds = [];
        _connectionIdsByGroupUser[groupUserKey] = connectionIds;
      }

      connectionIds.Add(connectionId);
    }
  }

  public bool TryUnregisterLeave(string connectionId, Guid groupId)
  {
    lock (_syncLock)
    {
      if (!_connectionsById.TryGetValue(connectionId, out var connectionState))
      {
        return false;
      }

      connectionState.TypingTimestamps.Remove(groupId);
      var wasJoined = connectionState.JoinedGroupIds.Remove(groupId);
      if (wasJoined)
      {
        RemoveFromGroupUserIndex(groupId, connectionState.UserId, connectionId);
      }

      PruneIfEmpty(connectionId, connectionState);
      return wasJoined;
    }
  }

  public bool TryAcquireTypingSlot(
    string connectionId,
    Guid userId,
    Guid groupId,
    DateTimeOffset currentTime,
    TimeSpan throttleInterval)
  {
    lock (_syncLock)
    {
      if (!_connectionsById.TryGetValue(connectionId, out var connectionState))
      {
        connectionState = new ConnectionState(userId);
        _connectionsById[connectionId] = connectionState;
      }

      if (connectionState.TypingTimestamps.TryGetValue(groupId, out var lastTypingAt) &&
          currentTime - lastTypingAt < throttleInterval)
      {
        return false;
      }

      connectionState.TypingTimestamps[groupId] = currentTime;
      return true;
    }
  }

  public (Guid? UserId, IReadOnlyList<Guid> GroupIds) RemoveConnection(string connectionId)
  {
    lock (_syncLock)
    {
      if (!_connectionsById.Remove(connectionId, out var connectionState))
      {
        return (null, Array.Empty<Guid>());
      }

      if (connectionState.JoinedGroupIds.Count == 0)
      {
        return (connectionState.UserId, Array.Empty<Guid>());
      }

      var joinedGroupIds = connectionState.JoinedGroupIds.ToList();
      foreach (var groupId in joinedGroupIds)
      {
        RemoveFromGroupUserIndex(groupId, connectionState.UserId, connectionId);
      }

      return (connectionState.UserId, joinedGroupIds);
    }
  }

  public IReadOnlyList<string> DetachUserFromGroup(Guid groupId, Guid userId)
  {
    lock (_syncLock)
    {
      var groupUserKey = (groupId, userId);
      if (!_connectionIdsByGroupUser.Remove(groupUserKey, out var connectionIds))
      {
        return Array.Empty<string>();
      }

      var detachedConnectionIds = connectionIds.ToList();
      foreach (var connectionId in detachedConnectionIds)
      {
        if (_connectionsById.TryGetValue(connectionId, out var connectionState))
        {
          connectionState.JoinedGroupIds.Remove(groupId);
          connectionState.TypingTimestamps.Remove(groupId);
          PruneIfEmpty(connectionId, connectionState);
        }
      }

      return detachedConnectionIds;
    }
  }

  private void RemoveFromGroupUserIndex(Guid groupId, Guid userId, string connectionId)
  {
    var groupUserKey = (groupId, userId);
    if (_connectionIdsByGroupUser.TryGetValue(groupUserKey, out var connectionIds))
    {
      connectionIds.Remove(connectionId);
      if (connectionIds.Count == 0)
      {
        _connectionIdsByGroupUser.Remove(groupUserKey);
      }
    }
  }

  private void PruneIfEmpty(string connectionId, ConnectionState connectionState)
  {
    if (connectionState.JoinedGroupIds.Count == 0 && connectionState.TypingTimestamps.Count == 0)
    {
      _connectionsById.Remove(connectionId);
    }
  }
}
