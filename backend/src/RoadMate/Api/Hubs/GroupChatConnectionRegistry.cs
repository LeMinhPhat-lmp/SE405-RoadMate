namespace RoadMate.Api.Hubs;

/// <summary>Thread-safe tracker mapping SignalR connection IDs to joined group memberships, typing timestamps, and per-user message rate limits.</summary>
public sealed class GroupChatConnectionRegistry
{
  private sealed class ConnectionState(Guid userId)
  {
    public Guid UserId { get; } = userId;
    public HashSet<Guid> JoinedGroupIds { get; } = [];
    public Dictionary<(Guid GroupId, bool IsTyping), DateTimeOffset> TypingTimestamps { get; } = [];
  }

  private readonly Lock _syncLock = new();
  private readonly HashSet<string> _activeConnections = [];
  private readonly Dictionary<string, ConnectionState> _connectionsById = [];
  private readonly Dictionary<(Guid GroupId, Guid UserId), HashSet<string>> _connectionIdsByGroupUser = [];
  private readonly Dictionary<Guid, Queue<DateTimeOffset>> _messageTimestampsByUser = [];

  public void RegisterConnected(string connectionId, Guid userId)
  {
    lock (_syncLock)
    {
      _activeConnections.Add(connectionId);
      if (!_connectionsById.ContainsKey(connectionId))
      {
        _connectionsById[connectionId] = new ConnectionState(userId);
      }
    }
  }

  public bool TryRegisterJoin(string connectionId, Guid userId, Guid groupId, out bool becameOnline)
  {
    lock (_syncLock)
    {
      if (!_activeConnections.Contains(connectionId))
      {
        becameOnline = false;
        return false;
      }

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

      var wasEmpty = connectionIds.Count == 0;
      connectionIds.Add(connectionId);
      becameOnline = wasEmpty;
      return true;
    }
  }

  public Guid[] OnlineMembers(Guid groupId)
  {
    lock (_syncLock)
    {
      return _connectionIdsByGroupUser.Keys
        .Where(key => key.GroupId == groupId)
        .Select(key => key.UserId)
        .ToArray();
    }
  }

  public bool IsConnectionInGroup(string connectionId, Guid groupId)
  {
    lock (_syncLock)
    {
      return _activeConnections.Contains(connectionId) &&
        _connectionsById.TryGetValue(connectionId, out var connectionState) &&
        connectionState.JoinedGroupIds.Contains(groupId);
    }
  }

  public bool TryUnregisterLeave(string connectionId, Guid groupId, out bool wentOffline)
  {
    lock (_syncLock)
    {
      wentOffline = false;
      if (!_connectionsById.TryGetValue(connectionId, out var connectionState))
      {
        return false;
      }

      connectionState.TypingTimestamps.Remove((groupId, true));
      connectionState.TypingTimestamps.Remove((groupId, false));
      var wasJoined = connectionState.JoinedGroupIds.Remove(groupId);
      if (wasJoined)
      {
        wentOffline = RemoveFromGroupUserIndex(groupId, connectionState.UserId, connectionId);
      }

      PruneIfEmpty(connectionId, connectionState);
      return wasJoined;
    }
  }

  public bool TryAcquireTypingSlot(
    string connectionId,
    Guid userId,
    Guid groupId,
    bool isTyping,
    DateTimeOffset currentTime,
    TimeSpan throttleInterval)
  {
    lock (_syncLock)
    {
      if (!_activeConnections.Contains(connectionId))
      {
        return false;
      }

      if (!_connectionsById.TryGetValue(connectionId, out var connectionState))
      {
        connectionState = new ConnectionState(userId);
        _connectionsById[connectionId] = connectionState;
      }

      var typingKey = (groupId, isTyping);
      if (connectionState.TypingTimestamps.TryGetValue(typingKey, out var lastTypingAt) &&
          currentTime - lastTypingAt < throttleInterval)
      {
        return false;
      }

      connectionState.TypingTimestamps[typingKey] = currentTime;
      return true;
    }
  }

  public bool TryAcquireMessageSlot(Guid userId, DateTimeOffset currentTime, int maxMessages, TimeSpan window)
  {
    lock (_syncLock)
    {
      if (!_messageTimestampsByUser.TryGetValue(userId, out var timestamps))
      {
        timestamps = new Queue<DateTimeOffset>();
        _messageTimestampsByUser[userId] = timestamps;
      }

      var cutoff = currentTime - window;
      while (timestamps.Count > 0 && timestamps.Peek() <= cutoff)
      {
        timestamps.Dequeue();
      }

      if (timestamps.Count >= maxMessages)
      {
        return false;
      }

      timestamps.Enqueue(currentTime);
      return true;
    }
  }

  public (Guid? UserId, IReadOnlyList<Guid> OfflineGroupIds) RemoveConnection(string connectionId)
  {
    lock (_syncLock)
    {
      _activeConnections.Remove(connectionId);
      if (!_connectionsById.Remove(connectionId, out var connectionState))
      {
        return (null, Array.Empty<Guid>());
      }

      if (connectionState.JoinedGroupIds.Count == 0)
      {
        return (connectionState.UserId, Array.Empty<Guid>());
      }

      var offlineGroupIds = new List<Guid>();
      foreach (var groupId in connectionState.JoinedGroupIds)
      {
        if (RemoveFromGroupUserIndex(groupId, connectionState.UserId, connectionId))
        {
          offlineGroupIds.Add(groupId);
        }
      }

      return (connectionState.UserId, offlineGroupIds);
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
          connectionState.TypingTimestamps.Remove((groupId, true));
          connectionState.TypingTimestamps.Remove((groupId, false));
          PruneIfEmpty(connectionId, connectionState);
        }
      }

      return detachedConnectionIds;
    }
  }

  private bool RemoveFromGroupUserIndex(Guid groupId, Guid userId, string connectionId)
  {
    var groupUserKey = (groupId, userId);
    if (_connectionIdsByGroupUser.TryGetValue(groupUserKey, out var connectionIds))
    {
      connectionIds.Remove(connectionId);
      if (connectionIds.Count == 0)
      {
        _connectionIdsByGroupUser.Remove(groupUserKey);
        return true;
      }
    }
    return false;
  }

  private void PruneIfEmpty(string connectionId, ConnectionState connectionState)
  {
    if (!_activeConnections.Contains(connectionId) &&
        connectionState.JoinedGroupIds.Count == 0 &&
        connectionState.TypingTimestamps.Count == 0)
    {
      _connectionsById.Remove(connectionId);
    }
  }
}
