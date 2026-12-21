using RoadMate.Domain.Abstractions;

namespace RoadMate.Domain.Admin;

/// <summary>Immutable audit trail for administrative actions. Auditable only (never soft-deleted).</summary>
public sealed class AdminAuditLog : AuditableEntity, IAggregateRoot
{
  private AdminAuditLog() { }

  public Guid ActorUserId { get; private set; }
  public string Action { get; private set; } = string.Empty;
  public string TargetType { get; private set; } = string.Empty;
  public string? TargetId { get; private set; }
  public string Summary { get; private set; } = string.Empty;
  public string? MetadataJson { get; private set; }

  public static AdminAuditLog Record(
    Guid actorUserId,
    string action,
    string targetType,
    string? targetId,
    string summary,
    string? metadataJson = null)
  {
    var normalizedSummary = summary.Trim();
    if (normalizedSummary.Length > AdminErrors.MaxAuditSummaryLength)
    {
      normalizedSummary = normalizedSummary[..AdminErrors.MaxAuditSummaryLength];
    }

    var normalizedMetadata = string.IsNullOrWhiteSpace(metadataJson) ? null : metadataJson.Trim();
    if (normalizedMetadata is { Length: > AdminErrors.MaxAuditMetadataLength })
    {
      normalizedMetadata = normalizedMetadata[..AdminErrors.MaxAuditMetadataLength];
    }

    return new AdminAuditLog
    {
      Id = Guid.NewGuid(),
      ActorUserId = actorUserId,
      Action = action.Trim(),
      TargetType = targetType.Trim(),
      TargetId = string.IsNullOrWhiteSpace(targetId) ? null : targetId.Trim(),
      Summary = normalizedSummary,
      MetadataJson = normalizedMetadata
    };
  }
}
