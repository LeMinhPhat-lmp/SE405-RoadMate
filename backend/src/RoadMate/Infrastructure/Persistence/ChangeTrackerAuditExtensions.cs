using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using RoadMate.Domain.Abstractions;
using RoadMate.Domain.Common;
using RoadMate.Domain.Users;

namespace RoadMate.Infrastructure.Persistence;

public static class ChangeTrackerAuditExtensions
{
  /// <summary>
  /// Tự gán CreatedAt/By, UpdatedAt/By (setter của entity là private nên đi qua ChangeTracker).
  /// Gọi ngay trước SaveChanges.
  /// </summary>
  public static void ApplyAudit(this ChangeTracker changeTracker, Guid actorUserId, DateTimeOffset timestamp)
  {
    changeTracker.DetectChanges();
    foreach (var entityEntry in changeTracker.Entries<IAuditableEntity>())
    {
      switch (entityEntry.State)
      {
        case EntityState.Added:
          entityEntry.Property(nameof(IAuditableEntity.CreatedAt)).CurrentValue = timestamp;
          // POST /auth/sync: user vừa tạo chưa có "người thực hiện" -> tự tạo chính nó
          entityEntry.Property(nameof(IAuditableEntity.CreatedBy)).CurrentValue =
            actorUserId == AuditConstants.SystemUserId && entityEntry.Entity is User user ? user.Id : actorUserId;
          break;
        case EntityState.Modified:
          entityEntry.Property(nameof(IAuditableEntity.CreatedAt)).IsModified = false;
          entityEntry.Property(nameof(IAuditableEntity.CreatedBy)).IsModified = false;
          entityEntry.Property(nameof(IAuditableEntity.UpdatedAt)).CurrentValue = timestamp;
          entityEntry.Property(nameof(IAuditableEntity.UpdatedBy)).CurrentValue = actorUserId;
          break;
      }
    }
  }
}
