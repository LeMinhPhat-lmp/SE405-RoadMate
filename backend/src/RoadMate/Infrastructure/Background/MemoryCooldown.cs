using System.Collections.Concurrent;
using RoadMate.Application.Abstractions.Messaging;

namespace RoadMate.Infrastructure.Background;

/// <summary>Thread-safe, bounded per-instance cooldown backed by <see cref="TimeProvider"/>.</summary>
public sealed class MemoryCooldown(TimeProvider timeProvider) : ICooldown
{
  private const int MaxEntries = 10_000;
  private readonly ConcurrentDictionary<string, DateTimeOffset> _expirations = new(StringComparer.Ordinal);

  public bool IsActive(string key) =>
    !string.IsNullOrEmpty(key) &&
    _expirations.TryGetValue(key, out var existingExpiry) &&
    existingExpiry > timeProvider.GetUtcNow();

  public bool TryAcquire(string key, TimeSpan duration)
  {
    if (string.IsNullOrEmpty(key)) return false;
    if (duration <= TimeSpan.Zero) return true;

    var now = timeProvider.GetUtcNow();
    var newExpiry = now + duration;

    if (_expirations.Count >= MaxEntries) PruneExpired(now);

    while (true)
    {
      if (_expirations.TryGetValue(key, out var existingExpiry))
      {
        if (existingExpiry > now) return false;
        if (_expirations.TryUpdate(key, newExpiry, existingExpiry)) return true;
      }
      else
      {
        if (_expirations.TryAdd(key, newExpiry)) return true;
      }
    }
  }

  private void PruneExpired(DateTimeOffset now)
  {
    foreach (var (key, expiry) in _expirations)
    {
      if (expiry <= now) _expirations.TryRemove(new KeyValuePair<string, DateTimeOffset>(key, expiry));
    }
  }
}
