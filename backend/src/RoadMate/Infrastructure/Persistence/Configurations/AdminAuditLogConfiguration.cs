using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using RoadMate.Domain.Admin;

namespace RoadMate.Infrastructure.Persistence.Configurations;

public sealed class AdminAuditLogConfiguration : IEntityTypeConfiguration<AdminAuditLog>
{
  public void Configure(EntityTypeBuilder<AdminAuditLog> entityBuilder)
  {
    entityBuilder.Property(log => log.Action).HasMaxLength(80).IsRequired();
    entityBuilder.Property(log => log.TargetType).HasMaxLength(40).IsRequired();
    entityBuilder.Property(log => log.TargetId).HasMaxLength(80);
    entityBuilder.Property(log => log.Summary).HasMaxLength(AdminErrors.MaxAuditSummaryLength).IsRequired();
    entityBuilder.Property(log => log.MetadataJson).HasMaxLength(AdminErrors.MaxAuditMetadataLength);

    entityBuilder.HasIndex(log => new { log.CreatedAt, log.Id });
    entityBuilder.HasIndex(log => new { log.ActorUserId, log.CreatedAt, log.Id });
    entityBuilder.HasIndex(log => new { log.TargetType, log.TargetId });
  }
}
