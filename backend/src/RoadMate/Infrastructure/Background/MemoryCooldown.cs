using System.Collections.Concurrent;
using Microsoft.Extensions.Options;
using RoadMate.Application.Abstractions.Caching;
using RoadMate.Application.Abstractions.Messaging;

namespace RoadMate.Infrastructure.Background;

/// <summary>Thread-safe, bounded per-instance cooldown backed by <see cref="TimeProvider"/>.</summary>
public sealed class MemoryCooldown : ICooldown
{
  private readonly TimeProvider _timeProvider;
  private readonly int _maxEntries;
  private readonly ConcurrentDictionary<string, DateTimeOffset> _expirations = new(StringComparer.Ordinal);

  public MemoryCooldown(TimeProvider timeProvider, IOptions<CacheOptions>? cacheOptions = null)
  {
    _timeProvider = timeProvider;
    _maxEntries = Math.Max(1, cacheOptions?.Value.CooldownMaxEntries ?? 10_000);
  }

  public ValueTask<bool> IsActiveAsync(string key, CancellationToken cancellationToken = default) =>
    ValueTask.FromResult(IsActive(key));

  public ValueTask<bool> TryAcquireAsync(string key, TimeSpan duration, CancellationToken cancellationToken = default) =>
    ValueTask.FromResult(TryAcquire(key, duration));

  private bool IsActive(string key) =>
    !string.IsNullOrEmpty(key) &&
    _expirations.TryGetValue(key, out var existingExpiry) &&
    existingExpiry > _timeProvider.GetUtcNow();

  private bool TryAcquire(string key, TimeSpan duration)
  {
    if (string.IsNullOrEmpty(key)) return false;
    if (duration <= TimeSpan.Zero) return true;

    var now = _timeProvider.GetUtcNow();
    var newExpiry = now + duration;

    if (_expirations.Count >= _maxEntries) PruneExpired(now);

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
