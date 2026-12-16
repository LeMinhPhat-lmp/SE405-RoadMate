namespace RoadMate.Application.Abstractions.Caching;

/// <summary>Result of a cache lookup, distinguishing a miss from a stored value (including value types).</summary>
public readonly record struct CacheLookup<T>(bool Found, T? Value)
{
  public static CacheLookup<T> Miss => new(false, default);
  public static CacheLookup<T> Hit(T value) => new(true, value);
}

/// <summary>Application-level cache port implemented by Memory, Redis, or Hybrid (L1+L2) adapters.</summary>
public interface IAppCache
{
  ValueTask<CacheLookup<T>> TryGetAsync<T>(string key, CancellationToken cancellationToken = default);
  ValueTask SetAsync<T>(string key, T value, TimeSpan timeToLive, CancellationToken cancellationToken = default);
  ValueTask RemoveAsync(string key, CancellationToken cancellationToken = default);
}
