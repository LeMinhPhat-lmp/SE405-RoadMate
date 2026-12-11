using Microsoft.EntityFrameworkCore;
using RoadMate.Infrastructure.Persistence;

namespace RoadMate.Api.Startup;

public static class DatabaseExtensions
{
  /// <summary>
  /// Database:AutoMigrate=true (hoặc khoá cũ Database:EnsureCreated=true) -> áp dụng EF Core migrations khi khởi động.
  /// </summary>
  public static void EnsureDatabaseCreatedIfConfigured(this WebApplication webApplication)
  {
    var shouldMigrate = webApplication.Configuration.GetValue<bool>("Database:AutoMigrate")
      || webApplication.Configuration.GetValue<bool>("Database:EnsureCreated");
    if (!shouldMigrate) return;

    using var serviceScope = webApplication.Services.CreateScope();
    serviceScope.ServiceProvider.GetRequiredService<AppDbContext>().Database.Migrate();
  }
}
