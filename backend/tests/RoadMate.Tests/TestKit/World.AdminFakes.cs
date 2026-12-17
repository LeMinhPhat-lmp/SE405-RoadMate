using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using RoadMate.Application.Abstractions.Caching;
using RoadMate.Application.Abstractions.Identity;
using RoadMate.Domain.Users;

namespace RoadMate.Tests.TestKit;

public sealed partial class World
{
  public sealed class RecordingAdminClaimsSync : IAdminClaimsSync
  {
    public List<(string FirebaseUid, UserRole Role)> Calls { get; } = [];

    public Task SyncRoleAsync(string firebaseUid, UserRole role, CancellationToken cancellationToken = default)
    {
      Calls.Add((firebaseUid, role));
      return Task.CompletedTask;
    }
  }

  public sealed class InMemoryAppCache : IAppCache
  {
    private readonly Dictionary<string, object?> _store = new(StringComparer.Ordinal);
    public List<string> RemovedKeys { get; } = [];

    public ValueTask<CacheLookup<T>> TryGetAsync<T>(string key, CancellationToken cancellationToken = default)
    {
      if (_store.TryGetValue(key, out var raw) && raw is T typed)
      {
        return ValueTask.FromResult(CacheLookup<T>.Hit(typed));
      }
      return ValueTask.FromResult(CacheLookup<T>.Miss);
    }

    public ValueTask SetAsync<T>(string key, T value, TimeSpan timeToLive, CancellationToken cancellationToken = default)
    {
      _store[key] = value;
      return ValueTask.CompletedTask;
    }

    public ValueTask RemoveAsync(string key, CancellationToken cancellationToken = default)
    {
      _store.Remove(key);
      RemovedKeys.Add(key);
      return ValueTask.CompletedTask;
    }
  }
}
