using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore;
using RoadMate.Domain.Abstractions;

namespace RoadMate.Infrastructure.Persistence;

public static class ModelBuilderExtensions
{
  /// <summary>Mọi Entity đều tự sinh Id bằng Guid.NewGuid() trong Domain; cấu hình ValueGeneratedNever để EF Core nhận diện entity con thêm vào aggregate đang tracked là Added thay vì Modified.</summary>
  public static ModelBuilder ApplyClientGeneratedIds(this ModelBuilder modelBuilder)
  {
    foreach (var entityType in modelBuilder.Model.GetEntityTypes().Where(entityMetadata => typeof(Entity).IsAssignableFrom(entityMetadata.ClrType)))
    {
      modelBuilder.Entity(entityType.ClrType).Property(nameof(Entity.Id)).ValueGeneratedNever();
    }
    return modelBuilder;
  }

  /// <summary>Mọi entity ISoftDeletableEntity tự động ẩn bản ghi đã xoá mềm (dùng IgnoreQueryFilters() để xem lại).</summary>
  public static ModelBuilder ApplySoftDeleteQueryFilters(this ModelBuilder modelBuilder)
  {
    foreach (var entityType in modelBuilder.Model.GetEntityTypes().Where(entityMetadata => typeof(ISoftDeletableEntity).IsAssignableFrom(entityMetadata.ClrType)))
    {
      var entityParameter = Expression.Parameter(entityType.ClrType, "e");
      var deletedAtProperty = Expression.Property(entityParameter, nameof(ISoftDeletableEntity.DeletedAt));
      var filterExpression = Expression.Equal(deletedAtProperty, Expression.Constant(null, typeof(DateTimeOffset?)));
      entityType.SetQueryFilter(Expression.Lambda(filterExpression, entityParameter));
    }
    return modelBuilder;
  }
}
