namespace RoadMate.Application.Abstractions.Messaging;

/// <summary>
/// Distributed mutual-exclusion lock so singleton background monitor ticks only run on one instance at a time.
/// </summary>
public interface IDistributedLock
{
  /// <summary>
  /// Tries to acquire <paramref name="lockName"/> without blocking; runs <paramref name="action"/> and returns <c>true</c>
  /// when acquired, or returns <c>false</c> immediately if another instance already holds the lock.
  /// </summary>
  Task<bool> TryRunWithLockAsync(string lockName, Func<CancellationToken, Task> action, CancellationToken cancellationToken = default);
}
