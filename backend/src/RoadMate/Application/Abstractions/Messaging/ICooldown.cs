namespace RoadMate.Application.Abstractions.Messaging;

/// <summary>Short-lived "do not repeat" memory (single instance; resets on restart). False while the key is still cooling down.</summary>
public interface ICooldown
{
  bool IsActive(string key);
  bool TryAcquire(string key, TimeSpan duration);
}
