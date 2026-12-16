namespace RoadMate.Application.Abstractions.Messaging;

/// <summary>Short-lived "do not repeat" gate (in-memory or distributed via Redis). False while the key is still cooling down.</summary>
public interface ICooldown
{
  ValueTask<bool> IsActiveAsync(string key, CancellationToken cancellationToken = default);
  ValueTask<bool> TryAcquireAsync(string key, TimeSpan duration, CancellationToken cancellationToken = default);
}
