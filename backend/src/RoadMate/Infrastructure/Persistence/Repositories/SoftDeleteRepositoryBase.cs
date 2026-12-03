using Microsoft.EntityFrameworkCore;
using RoadMate.Application.Abstractions.Identity;
using RoadMate.Application.Abstractions.Persistence;
using RoadMate.Domain.Abstractions;
using RoadMate.Domain.Common;

namespace RoadMate.Infrastructure.Persistence.Repositories;

/// <summary>Soft delete goes through the entity (private setters), stamped with the acting user and the clock; never physically deletes rows.</summary>
public abstract class SoftDeleteRepositoryBase<T>(AppDbContext dbContext, ICurrentUser currentUser, TimeProvider timeProvider)
  : RepositoryBase<T>(dbContext), ISoftDeleteRepository<T> where T : Entity, ISoftDeletableEntity
{
  public void Delete(T entity)
  {
    MarkDeleted(entity, currentUser.UserId ?? AuditConstants.SystemUserId, timeProvider.GetUtcNow());
  }

  public void DeleteRange(IEnumerable<T> entities)
  {
    var actorUserId = currentUser.UserId ?? AuditConstants.SystemUserId;
    var deletedAt = timeProvider.GetUtcNow();
    foreach (var entity in entities) MarkDeleted(entity, actorUserId, deletedAt);
  }

  private void MarkDeleted(T entity, Guid actorUserId, DateTimeOffset deletedAt)
  {
    if (Db.Entry(entity).State == EntityState.Detached) Set.Attach(entity);
    entity.SoftDelete(actorUserId, deletedAt);
  }
}
