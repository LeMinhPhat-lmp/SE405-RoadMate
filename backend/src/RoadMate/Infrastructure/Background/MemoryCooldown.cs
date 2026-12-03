using Microsoft.Extensions.Caching.Memory;
using RoadMate.Application.Abstractions.Messaging;

namespace RoadMate.Infrastructure.Background;

/// <summary>Single-instance "do not repeat" memory (resets on restart).</summary>
public sealed class MemoryCooldown(IMemoryCache memoryCache) : ICooldown
{
  public bool TryAcquire(string key, TimeSpan duration)
  {
    if (memoryCache.TryGetValue(key, out _)) return false;
    memoryCache.Set(key, true, duration);
    return true;
  }
}
