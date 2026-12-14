using RoadMate.Domain.Abstractions;
using RoadMate.Domain.Common;
using RoadMate.Domain.Users;

namespace RoadMate.Domain.Alerts;

/// <summary>
/// Transactional-outbox row: one SMS/push to one contact for one alert event. Unique (AlertId, ContactId, Channel, Kind, Sequence),
/// so planning is idempotent. State machine: Queued → Processing → Sent | Queued(retry) | Failed; Skipped is terminal (dry-run).
/// </summary>
public sealed class NotificationDelivery : Entity
{
  private NotificationDelivery() { }

  public Guid AlertId { get; private set; }
  public Guid? ContactId { get; private set; }
  public DeliveryChannel Channel { get; private set; }
  public NotificationKind Kind { get; private set; }
  public int Sequence { get; private set; }
  public DeliveryStatus Status { get; private set; }
  public int Attempts { get; private set; }
  public DateTimeOffset NextAttemptAt { get; private set; }
  public DateTimeOffset? LockedUntil { get; private set; }
  public string? LockedBy { get; private set; }
  public string? ProviderMessageId { get; private set; }
  public string? Error { get; private set; }
  public DateTimeOffset CreatedAt { get; private set; }
  public DateTimeOffset? SentAt { get; private set; }
  public Alert? Alert { get; private set; }
  public EmergencyContact? Contact { get; private set; }

  public static NotificationDelivery Queue(Guid alertId, Guid? contactId, DeliveryChannel channel, NotificationKind kind, int sequence, DateTimeOffset now) =>
    new()
    {
      Id = Guid.NewGuid(),
      AlertId = alertId,
      ContactId = contactId,
      Channel = channel,
      Kind = kind,
      Sequence = sequence,
      Status = DeliveryStatus.Queued,
      NextAttemptAt = now,
      CreatedAt = now
    };

  public Result Skip(string reason, DateTimeOffset now)
  {
    if (Status != DeliveryStatus.Queued)
    {
      return Errors.DeliveryInvalidState;
    }
    Status = DeliveryStatus.Skipped;
    ProviderMessageId = reason;
    SentAt = null;
    NextAttemptAt = now;
    return Result.Success();
  }

  public Result Abandon(string reason, DateTimeOffset now)
  {
    if (Status != DeliveryStatus.Queued && Status != DeliveryStatus.Processing)
    {
      return Errors.DeliveryInvalidState;
    }
    Status = DeliveryStatus.Skipped;
    ProviderMessageId = reason;
    LockedBy = null;
    LockedUntil = null;
    NextAttemptAt = now;
    return Result.Success();
  }

  public Result Claim(string workerId, DateTimeOffset currentTime, TimeSpan leaseDuration) =>
    Claim(workerId, currentTime, leaseDuration, maxAttempts: null);

  public Result Claim(string workerId, DateTimeOffset currentTime, TimeSpan leaseDuration, int? maxAttempts)
  {
    if (maxAttempts is { } limit && Attempts >= limit)
    {
      return Errors.DeliveryInvalidState;
    }
    bool isEligible = (Status == DeliveryStatus.Queued && NextAttemptAt <= currentTime)
                 || (Status == DeliveryStatus.Processing && LockedUntil.HasValue && LockedUntil.Value < currentTime);
    if (!isEligible)
    {
      return Errors.DeliveryInvalidState;
    }
    Status = DeliveryStatus.Processing;
    Attempts++;
    LockedBy = workerId;
    LockedUntil = currentTime + leaseDuration;
    return Result.Success();
  }

  public Result FailExpiredLease(string errorMessage)
  {
    if (Status != DeliveryStatus.Processing)
    {
      return Errors.DeliveryInvalidState;
    }
    Status = DeliveryStatus.Failed;
    LockedBy = null;
    LockedUntil = null;
    if (string.IsNullOrWhiteSpace(Error))
    {
      Error = errorMessage.Length > 500 ? errorMessage.Substring(0, 500) : errorMessage;
    }
    return Result.Success();
  }

  public Result MarkSent(string providerMessageId, DateTimeOffset sentAt)
  {
    if (Status != DeliveryStatus.Processing)
    {
      return Errors.DeliveryInvalidState;
    }
    Status = DeliveryStatus.Sent;
    ProviderMessageId = providerMessageId;
    SentAt = sentAt;
    Error = null;
    LockedBy = null;
    LockedUntil = null;
    return Result.Success();
  }

  public Result MarkPermanentlyFailed(string errorMessage)
  {
    if (Status != DeliveryStatus.Processing)
    {
      return Errors.DeliveryInvalidState;
    }
    Error = errorMessage.Length > 500 ? errorMessage.Substring(0, 500) : errorMessage;
    LockedBy = null;
    LockedUntil = null;
    Status = DeliveryStatus.Failed;
    return Result.Success();
  }

  public Result MarkFailed(string errorMessage, DateTimeOffset failedAt, DeliveryRetryPolicy retryPolicy)
  {
    if (Status != DeliveryStatus.Processing)
    {
      return Errors.DeliveryInvalidState;
    }
    Error = errorMessage.Length > 500 ? errorMessage.Substring(0, 500) : errorMessage;
    LockedBy = null;
    LockedUntil = null;
    if (Attempts < retryPolicy.MaxAttempts)
    {
      Status = DeliveryStatus.Queued;
      var backoffIndex = Math.Min(Attempts, retryPolicy.Backoff.Count) - 1;
      NextAttemptAt = failedAt + retryPolicy.Backoff[backoffIndex];
    }
    else
    {
      Status = DeliveryStatus.Failed;
    }
    return Result.Success();
  }
}
